#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""wp_posts_export.py

Exporta TODAS las entradas de un blog WordPress (WordPress.com gratuito/de pago
o instalación autoalojada) a PDF y/o DOCX usando únicamente su API REST pública.

Uso rápido:
    python wp_posts_export.py --site https://en.blog.wordpress.com --formats pdf docx

El script detecta automáticamente si el sitio es WordPress.com (usa
public-api.wordpress.com/wp/v2/sites/<dominio>/posts) o autoalojado
(usa <sitio>/wp-json/wp/v2/posts). Respeta paginación, filtros y imágenes.

Requiere Python >= 3.10. Dependencias: requests, beautifulsoup4, reportlab,
python-docx (ver requirements.txt).
"""

from __future__ import annotations

import argparse
import html as html_module
import logging
import os
import re
import sys
import time
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Dict, Iterable, Iterator, List, Optional, Sequence, Tuple
from urllib.parse import urljoin, urlparse

try:
    import requests
    from bs4 import BeautifulSoup, NavigableString, Tag
except ImportError as exc:  # pragma: no cover
    sys.stderr.write(
        "Faltan dependencias. Instala con: pip install -r requirements.txt\n"
        f"Detalle: {exc}\n"
    )
    raise SystemExit(2)

LOG = logging.getLogger("wp_posts_export")
VERSION = "1.0.0"
DEFAULT_PER_PAGE = 100
DEFAULT_TIMEOUT = 30
DEFAULT_DELAY = 0.2
USER_AGENT = "wp-posts-export/1.0 (+https://github.com/BENDER35/wp-posts-export)"


# --------------------------------------------------------------------------- #
# Modelo de datos
# --------------------------------------------------------------------------- #
@dataclass
class Post:
    """Entrada normalizada, independiente del proveedor."""

    post_id: Any
    title: str
    url: str
    date: str
    modified: str
    status: str
    excerpt: str
    html: str
    author: str = ""
    tags: List[str] = field(default_factory=list)
    categories: List[str] = field(default_factory=list)
    images: List[Tuple[str, bytes]] = field(default_factory=list)

    @property
    def safe_filename(self) -> str:
        base = re.sub(r"[^\w\-ÁÉÍÓÚáéíóúÑñÜüÇç .()]", "", self.title).strip()
        base = re.sub(r"\s+", " ", base)[:80] or f"post-{self.post_id}"
        return f"{self.post_id}-{base}".replace(" ", "_")


# --------------------------------------------------------------------------- #
# Descubrimiento del tipo de blog
# --------------------------------------------------------------------------- #
def detect_source(site: str, session: requests.Session, timeout: int) -> Tuple[str, str]:
    """Devuelve (modo, base_url). modo es 'wordpress_com' o 'self_hosted'."""
    site = site.strip().rstrip("/")
    parsed = urlparse(site if "//" in site else f"https://{site}")
    host = parsed.netloc.lower()
    if not host:
        raise ValueError(f"No se puede interpretar la URL del sitio: {site!r}")
    if parsed.scheme not in ("http", "https"):
        scheme = "https"
    else:
        scheme = parsed.scheme

    clean = f"{scheme}://{host}{parsed.path.rstrip('/')}"

    # 1) WordPress.com: el dominio puede ser <blog>.wordpress.com o un dominio
    #    propio mapeado. La API pública acepta ambos como site.
    if host.endswith(".wordpress.com") or host == "wordpress.com":
        return "wordpress_com", f"https://public-api.wordpress.com/wp/v2/sites/{host}"

    # 2) Autoalojado: /wp-json/wp/v2/posts (probar primero para dominios propios;
    #    la API pública de WordPress.com devuelve 200 con [] para dominios ajenos).
    api_base = f"{clean}/wp-json/wp/v2"
    try:
        r = session.get(
            f"{api_base}/posts",
            params={"per_page": 1, "_fields": "id"},
            timeout=timeout,
            headers={"User-Agent": USER_AGENT},
        )
        if r.status_code == 200 and isinstance(r.json(), list):
            LOG.info("Sitio %s detectado como WordPress autoalojado", clean)
            return "self_hosted", api_base
        if r.status_code in (401, 403):
            LOG.info("Sitio %s requiere autenticación (autoalojado)", clean)
            return "self_hosted", api_base
    except (requests.RequestException, ValueError):
        pass

    # 3) Comprobar dominio propio de WordPress.com consultando su endpoint.
    #    Exigimos una lista con contenido para no confundir dominios ajenos.
    #    No enviamos credenciales básicas a un tercero (Automattic).
    pub_session = session
    if session.auth:
        pub_session = requests.Session()
        pub_session.headers.update(
            {k: v for k, v in session.headers.items() if k.lower() != "authorization"}
        )
    try:
        r = pub_session.get(
            f"https://public-api.wordpress.com/wp/v2/sites/{host}/posts",
            params={"number": 1, "_fields": "ID,URL"},
            timeout=min(timeout, 12),
            headers={"User-Agent": USER_AGENT},
        )
        if r.status_code == 200:
            data = r.json()
            if isinstance(data, list) and data and isinstance(data[0], dict) and data[0].get("ID"):
                LOG.info("Dominio %s detectado como WordPress.com", host)
                return "wordpress_com", f"https://public-api.wordpress.com/wp/v2/sites/{host}"
    except (requests.RequestException, ValueError):
        pass

    # 4) Último intento: quizá la URL era la raíz del sitio sin /wp-json.
    r = session.get(clean, timeout=timeout, headers={"User-Agent": USER_AGENT})
    if r.status_code == 200 and re.search(r"wp-content|wp-includes", r.text, re.I):
        LOG.info("Sitio %s parece WordPress (API no visible sin autenticación)", clean)
        return "self_hosted", api_base

    raise RuntimeError(
        f"No se pudo detectar una API WordPress en {site}. "
        "Comprueba la URL o usa --source manual si es WordPress.com con dominio propio."
    )


# --------------------------------------------------------------------------- #
# Clientes API
# --------------------------------------------------------------------------- #
class ApiError(RuntimeError):
    pass


def _get_json(
    session: requests.Session,
    url: str,
    params: Dict[str, Any],
    timeout: int,
    retries: int = 3,
) -> Tuple[Any, Dict[str, str]]:
    last: Optional[Exception] = None
    for intento in range(retries):
        try:
            resp = session.get(
                url,
                params=params,
                timeout=timeout,
                headers={"User-Agent": USER_AGENT, "Accept": "application/json"},
            )
            if resp.status_code == 429 or resp.status_code >= 500:
                wait = float(resp.headers.get("Retry-After", 2 ** intento))
                LOG.warning("HTTP %s en %s; reintentando en %.1fs", resp.status_code, url, wait)
                time.sleep(min(wait, 30))
                last = ApiError(f"HTTP {resp.status_code}")
                continue
            if resp.status_code >= 400:
                raise ApiError(f"HTTP {resp.status_code} en {url}: {resp.text[:200]}")
            return resp.json(), dict(resp.headers)
        except requests.RequestException as exc:
            last = exc
            time.sleep(1 + intento)
    raise ApiError(f"Fallaron {retries} intentos para {url}: {last}")


def _field(item: Any, key: str, default: str = "") -> str:
    """Extrae un campo renderizado de la API (string o dict con 'rendered')."""
    if isinstance(item, dict):
        value = item.get(key, default)
        if isinstance(value, dict):
            return str(value.get("rendered", default))
        return str(value) if value is not None else default
    return default


def strip_html(value: str) -> str:
    """Convierte HTML (incluido HTML escapado) en texto plano de una línea."""
    if not value:
        return ""
    text = html_module.unescape(value)
    if "<" in text and ">" in text:
        text = BeautifulSoup(text, "lxml").get_text(" ")
    return re.sub(r"\s+", " ", text).strip()


def _extract_terms(post: Dict[str, Any], taxonomy: str) -> List[str]:
    """Extrae nombres de términos. Self-hosted con _embed trae objetos en wp:term."""
    raw = post.get(taxonomy)
    names: List[str] = []
    if isinstance(raw, list):
        for item in raw:
            if isinstance(item, dict):
                names.append(html_module.unescape(_field(item, "name")))
            else:
                names.append(str(item))
    # Sustituir IDs por nombres usando _embedded["wp:term"] cuando exista.
    embedded = post.get("_embedded", {})
    terms = embedded.get("wp:term", []) if isinstance(embedded, dict) else []
    by_id: Dict[str, str] = {}
    for group in terms if isinstance(terms, list) else []:
        for term in group if isinstance(group, list) else []:
            if isinstance(term, dict) and "id" in term:
                by_id[str(term["id"])] = html_module.unescape(_field(term, "name"))
    if by_id:
        names = [by_id.get(n, n) for n in names]
    return names


_TERM_CACHE: Dict[Tuple[str, str, Tuple[str, ...]], List[str]] = {}


def resolve_terms(
    api_base: str,
    taxonomy: str,
    ids: Sequence[Any],
    session: requests.Session,
    timeout: int,
) -> List[str]:
    """Resuelve IDs de categorías/etiquetas a nombres (WordPress.com y REST estándar)."""
    claves = tuple(str(i) for i in ids if str(i).isdigit())
    if not claves:
        return []
    cache_key = (api_base, taxonomy, claves)
    if cache_key in _TERM_CACHE:
        return _TERM_CACHE[cache_key]
    nombres: List[str] = []
    # La API limita include a 100 elementos por petición.
    for i in range(0, len(claves), 100):
        chunk = claves[i : i + 100]
        try:
            data, _ = _get_json(
                session,
                f"{api_base}/{taxonomy}",
                {"include": ",".join(chunk), "per_page": 100, "_fields": "id,name"},
                timeout,
            )
            if isinstance(data, list):
                for item in data:
                    if isinstance(item, dict):
                        nombres.append(html_module.unescape(_field(item, "name")))
        except ApiError as exc:
            LOG.debug("No se pudieron resolver %s %s: %s", taxonomy, chunk[:3], exc)
    _TERM_CACHE[cache_key] = nombres
    return nombres


def fetch_posts_self_hosted(
    api_base: str,
    session: requests.Session,
    args: argparse.Namespace,
) -> List[Post]:
    url = f"{api_base}/posts"
    posts: List[Post] = []
    page = 1
    total_pages: Optional[int] = None
    params_base: Dict[str, Any] = {
        "per_page": args.per_page,
        "page": page,
        "orderby": "date",
        "order": "asc",
        "context": "view",
        "_embed": 1,
    }
    if args.status:
        params_base["status"] = (
            [s.strip() for s in args.status.split(",") if s.strip()]
            if "," in args.status
            else args.status
        )
    if args.after:
        params_base["after"] = args.after
    if args.before:
        params_base["before"] = args.before

    while True:
        params = dict(params_base, page=page)
        data, headers = _get_json(session, url, params, args.timeout)
        if not isinstance(data, list):
            raise ApiError(f"Respuesta inesperada de {url}: {type(data)}")
        if not data:
            break
        for raw in data:
            posts.append(
                Post(
                    post_id=raw.get("id"),
                    title=strip_html(_field(raw, "title", "(sin título)")),
                    url=str(raw.get("link", "")),
                    date=str(raw.get("date", "")),
                    modified=str(raw.get("modified", "")),
                    status=str(raw.get("status", "publish")),
                    excerpt=strip_html(_field(raw, "excerpt")),
                    html=_field(raw, "content"),
                    author=_embedded_author(raw),
                    tags=_extract_terms(raw, "tags"),
                    categories=_extract_terms(raw, "categories"),
                )
            )
        total_pages = int(headers.get("X-WP-TotalPages", page))
        LOG.info("Página %s/%s: %s entradas (total acumulado: %s)", page, total_pages, len(data), len(posts))
        if args.limit and len(posts) >= args.limit:
            posts = posts[: args.limit]
            break
        if page >= total_pages:
            break
        page += 1
        time.sleep(args.delay)

    if args.limit and total_pages and len(posts) < args.limit:
        LOG.warning("Se obtuvieron %s entradas; se solicitó un límite de %s", len(posts), args.limit)
    return posts


def _embedded_author(raw: Dict[str, Any]) -> str:
    embedded = raw.get("_embedded", {})
    authors = embedded.get("author", []) if isinstance(embedded, dict) else []
    if authors and isinstance(authors[0], dict):
        return html_module.unescape(_field(authors[0], "name"))
    return ""


def fetch_posts_wordpress_com(
    api_base: str,
    session: requests.Session,
    args: argparse.Namespace,
) -> List[Post]:
    url = f"{api_base}/posts"
    posts: List[Post] = []
    offset = 0
    page = 1
    while True:
        params: Dict[str, Any] = {
            "number": args.per_page,
            "offset": offset,
            "order_by": "date",
            "order": "asc",
        }
        if args.status:
            params["status"] = args.status
        if args.after:
            params["after"] = args.after
        if args.before:
            params["before"] = args.before
        data, _ = _get_json(session, url, params, args.timeout)
        if not isinstance(data, list) or not data:
            break
        for raw in data:
            tag_ids = raw.get("tags") if isinstance(raw.get("tags"), list) else []
            cat_ids = raw.get("categories") if isinstance(raw.get("categories"), list) else []
            posts.append(
                Post(
                    post_id=raw.get("id", raw.get("ID")),
                    title=strip_html(_field(raw, "title", "(sin título)")),
                    url=str(raw.get("link", raw.get("URL", ""))),
                    date=str(raw.get("date", "")),
                    modified=str(raw.get("modified", "")),
                    status=str(raw.get("status", "publish")),
                    excerpt=strip_html(_field(raw, "excerpt")),
                    html=_field(raw, "content"),
                    tags=resolve_terms(api_base, "tags", tag_ids, session, args.timeout)
                    if tag_ids
                    else _extract_terms(raw, "tags"),
                    categories=resolve_terms(api_base, "categories", cat_ids, session, args.timeout)
                    if cat_ids
                    else _extract_terms(raw, "categories"),
                )
            )
        LOG.info("Página %s (offset=%s): %s entradas (total acumulado: %s)", page, offset, len(data), len(posts))
        if args.limit and len(posts) >= args.limit:
            posts = posts[: args.limit]
            break
        if len(data) < args.per_page:
            break
        offset += len(data)
        page += 1
        time.sleep(args.delay)
    return posts


# --------------------------------------------------------------------------- #
# Procesamiento HTML
# --------------------------------------------------------------------------- #
def clean_html(raw_html: str, base_url: str) -> Tuple[str, List[str]]:
    """Limpia HTML y devuelve (html_limpio, urls_de_imágenes)."""
    soup = BeautifulSoup(raw_html or "", "lxml")
    for tag in soup.find_all(["script", "style", "noscript", "iframe", "form", "svg"]):
        tag.decompose()
    image_urls: List[str] = []
    for idx, img in enumerate(soup.find_all("img")):
        src = img.get("data-orig-file") or img.get("src") or img.get("data-src") or ""
        if not src:
            continue
        src = html_module.unescape(src)
        src = urljoin(base_url, src)
        src = src.replace("http://", "https://", 1) if src.startswith("http://") else src
        alt = img.get("alt") or ""
        image_urls.append(src)
        img["alt"] = alt or f"Imagen {idx + 1}"
        # Conservamos la imagen; se sustituirá por la descargada en el PDF.
        img["src"] = src
        for attr in ("srcset", "data-src", "data-orig-file", "class"):
            img.attrs.pop(attr, None)
    for a in soup.find_all("a", href=True):
        a["href"] = urljoin(base_url, html_module.unescape(a["href"]))
    return str(soup), image_urls


def download_image(
    url: str, session: requests.Session, timeout: int, cache: Dict[str, Optional[bytes]]
) -> Optional[bytes]:
    if url in cache:
        return cache[url]
    try:
        r = session.get(url, timeout=timeout, headers={"User-Agent": USER_AGENT})
        r.raise_for_status()
        ctype = r.headers.get("Content-Type", "")
        if "image" not in ctype or len(r.content) < 100:
            raise ValueError(f"no es imagen ({ctype}, {len(r.content)} bytes)")
        data = r.content
        # Convertir formatos no soportados por reportlab con Pillow si está disponible.
        try:
            from io import BytesIO

            from PIL import Image  # type: ignore

            with Image.open(BytesIO(data)) as im:
                if im.mode not in ("RGB", "L"):
                    im = im.convert("RGB")
                if im.format not in ("JPEG", "PNG"):
                    buf = BytesIO()
                    im.save(buf, format="PNG")
                    data = buf.getvalue()
        except ImportError:
            pass
        except Exception as exc:  # pragma: no cover
            LOG.debug("No se pudo normalizar %s: %s", url, exc)
        cache[url] = data
        return data
    except Exception as exc:
        LOG.debug("Imagen omitida %s: %s", url, exc)
        cache[url] = None
        return None


# --------------------------------------------------------------------------- #
# HTML -> bloques estructurados para DOCX y PDF
# --------------------------------------------------------------------------- #
@dataclass
class Block:
    kind: str  # h1..h6, p, li, oli, quote, image, hr, pre
    text: str = ""
    url: str = ""
    number: str = ""


def html_to_blocks(html: str) -> List[Block]:
    soup = BeautifulSoup(html or "", "lxml")
    for tag in soup.find_all(["script", "style", "noscript", "iframe", "form", "svg"]):
        tag.decompose()
    blocks: List[Block] = []

    def item_text(li: Tag) -> str:
        """Texto propio del <li>, sin el contenido de listas anidadas."""
        clone = BeautifulSoup(str(li), "lxml").find("li")
        if clone is None:
            return ""
        for sub in clone.find_all(["ul", "ol"]):
            sub.decompose()
        return re.sub(r"\s+", " ", clone.get_text(" ", strip=True)).strip()

    def walk_list(list_tag: Tag) -> None:
        ordered = list_tag.name.lower() == "ol"
        for n, li in enumerate(list_tag.find_all("li", recursive=False), 1):
            text = item_text(li)
            if text:
                blocks.append(Block("oli" if ordered else "li", text, number=str(n)))
            for sub in li.find_all(["ul", "ol"], recursive=False):
                walk_list(sub)

    def walk(node: Any) -> None:
        for child in node.children:
            if isinstance(child, NavigableString):
                text = re.sub(r"\s+", " ", str(child)).strip()
                if text:
                    blocks.append(Block("p", text))
                continue
            if not isinstance(child, Tag):
                continue
            name = child.name.lower()
            if name in ("h1", "h2", "h3", "h4", "h5", "h6"):
                text = child.get_text(" ", strip=True)
                if text:
                    blocks.append(Block(name, text))
            elif name == "p":
                text = child.get_text(" ", strip=True)
                if text:
                    blocks.append(Block("p", text))
            elif name in ("ul", "ol"):
                walk_list(child)
            elif name == "li":
                text = item_text(child)
                if text:
                    blocks.append(Block("li", text))
            elif name == "blockquote":
                text = child.get_text(" ", strip=True)
                if text:
                    blocks.append(Block("quote", text))
            elif name == "img":
                url = child.get("src") or child.get("data-orig-file") or ""
                if url:
                    blocks.append(Block("image", child.get("alt") or "", html_module.unescape(url)))
            elif name == "hr":
                blocks.append(Block("hr"))
            elif name == "br":
                blocks.append(Block("p", "\n"))
            elif name == "pre":
                blocks.append(Block("pre", child.get_text("\n", strip=True)))
            elif name == "table":
                for row in child.find_all("tr"):
                    cells = [c.get_text(" ", strip=True) for c in row.find_all(["th", "td"])]
                    if any(cells):
                        blocks.append(Block("p", " | ".join(cells)))
            elif name in ("figure", "div", "section", "article", "main", "header", "footer", "figcaption"):
                walk(child)
            else:
                walk(child)

    walk(soup)
    # Fusionar párrafos sueltos consecutivos que procedan de estilos inline.
    merged: List[Block] = []
    for block in blocks:
        if (
            merged
            and block.kind == "p"
            and merged[-1].kind == "p"
            and block.text != "\n"
            and merged[-1].text != "\n"
        ):
            merged[-1].text += " " + block.text
        else:
            merged.append(block)
    return merged


# --------------------------------------------------------------------------- #
# Escritura DOCX
# --------------------------------------------------------------------------- #
def _add_hyperlink(paragraph: Any, url: str, text: str) -> Any:
    """Añade un hipervínculo real a un párrafo de python-docx."""
    from docx.oxml.ns import qn
    from docx.oxml import OxmlElement

    part = paragraph.part
    r_id = part.relate_to(
        url,
        "http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink",
        is_external=True,
    )
    hyperlink = OxmlElement("w:hyperlink")
    hyperlink.set(qn("r:id"), r_id)
    new_run = OxmlElement("w:r")
    rPr = OxmlElement("w:rPr")
    rStyle = OxmlElement("w:rStyle")
    rStyle.set(qn("w:val"), "Hyperlink")
    rPr.append(rStyle)
    new_run.append(rPr)
    t = OxmlElement("w:t")
    t.text = text
    new_run.append(t)
    hyperlink.append(new_run)
    paragraph._p.append(hyperlink)
    return hyperlink


def write_docx(
    post: Post,
    blocks: List[Block],
    output: Path,
    img_cache: Dict[str, Optional[bytes]],
    session: requests.Session,
    timeout: int = DEFAULT_TIMEOUT,
) -> None:
    from docx import Document
    from docx.shared import Inches, Pt
    from io import BytesIO

    doc = Document()
    styles = doc.styles
    styles["Normal"].font.name = "Calibri"
    styles["Normal"].font.size = Pt(11)

    doc.add_heading(post.title or "(sin título)", level=0)
    meta = doc.add_paragraph()
    meta.add_run(f"Fecha: {post.date or 'N/A'}    Modificado: {post.modified or 'N/A'}\n").italic = True
    if post.author:
        meta.add_run(f"Autor: {post.author}\n").italic = True
    if post.url:
        meta.add_run("\n")
        _add_hyperlink(meta, post.url, post.url)
    if post.categories:
        doc.add_paragraph("Categorías: " + ", ".join(post.categories))
    if post.tags:
        doc.add_paragraph("Etiquetas: " + ", ".join(post.tags))
    if post.excerpt:
        p = doc.add_paragraph()
        run = p.add_run(post.excerpt)
        run.italic = True
    doc.add_paragraph()

    for block in blocks:
        if block.kind.startswith("h"):
            level = min(int(block.kind[1]), 4)
            doc.add_heading(block.text, level=level)
        elif block.kind == "p":
            doc.add_paragraph(block.text)
        elif block.kind == "li":
            doc.add_paragraph(block.text, style="List Bullet")
        elif block.kind == "oli":
            doc.add_paragraph(block.text, style="List Number")
        elif block.kind == "pre":
            p = doc.add_paragraph(block.text)
            p.style = doc.styles["No Spacing"]
            for run in p.runs:
                run.font.name = "Courier New"
        elif block.kind == "quote":
            p = doc.add_paragraph(block.text)
            p.style = doc.styles["Quote"]
        elif block.kind == "hr":
            doc.add_paragraph("—" * 20)
        elif block.kind == "image":
            data = download_image(block.url, session, timeout, img_cache)
            if data:
                try:
                    doc.add_picture(BytesIO(data), width=Inches(5.5))
                    if block.text:
                        doc.add_paragraph(block.text).alignment = 1
                except Exception as exc:
                    LOG.debug("No se pudo insertar imagen en DOCX %s: %s", block.url, exc)
                    doc.add_paragraph(f"[Imagen: {block.url}]")
            else:
                doc.add_paragraph(f"[Imagen no disponible: {block.url}]")
    doc.save(output)


# --------------------------------------------------------------------------- #
# Escritura PDF
# --------------------------------------------------------------------------- #
def _font_for(text: str, fonts: Dict[str, str]) -> str:
    """Selecciona una fuente TTF según los caracteres del texto."""
    if any("\u0400" <= ch <= "\u04ff" for ch in text):
        return fonts.get("cyrillic", "Helvetica")
    if any("\u0600" <= ch <= "\u06ff" for ch in text):
        return fonts.get("arabic", "Helvetica")
    if any("\u4e00" <= ch <= "\u9fff" or "\u3040" <= ch <= "\u30ff" for ch in text):
        return fonts.get("cjk", "Helvetica")
    return fonts.get("regular", "Helvetica")


def write_pdf(
    post: Post,
    blocks: List[Block],
    output: Path,
    img_cache: Dict[str, Optional[bytes]],
    session: requests.Session,
    fonts: Dict[str, str],
    timeout: int,
) -> None:
    from reportlab.lib import colors
    from reportlab.lib.enums import TA_CENTER
    from reportlab.lib.pagesizes import A4
    from reportlab.lib.styles import ParagraphStyle, getSampleStyleSheet
    from reportlab.lib.units import cm
    from reportlab.pdfbase import pdfmetrics
    from reportlab.pdfbase.ttfonts import TTFont
    from reportlab.platypus import (
        BaseDocTemplate,
        Frame,
        Image,
        KeepTogether,
        PageBreak,
        PageTemplate,
        Paragraph,
        Spacer,
    )
    from io import BytesIO

    for name, path in list(fonts.items()):
        if Path(path).is_file():
            try:
                # Nombre de fuente único y válido para reportlab.
                font_name = f"WPFont-{name}"
                pdfmetrics.registerFont(TTFont(font_name, path))
                fonts[name] = font_name
                LOG.debug("Fuente registrada: %s -> %s", font_name, path)
            except Exception as exc:
                LOG.warning("No se pudo registrar la fuente %s: %s", path, exc)
                fonts.pop(name, None)

    styles = getSampleStyleSheet()
    base = styles["BodyText"]
    base.fontName = fonts.get("regular", "Helvetica")
    base.fontSize = 10
    base.leading = 14
    base.spaceAfter = 6

    hstyles: Dict[str, ParagraphStyle] = {}
    for level in range(1, 7):
        hstyles[f"h{level}"] = ParagraphStyle(
            f"H{level}",
            parent=styles["Heading1"],
            fontName=base.fontName,
            fontSize=max(11, 18 - level),
            leading=max(14, 22 - level),
            spaceBefore=12,
            spaceAfter=6,
            textColor=colors.HexColor("#1a3d6d"),
        )
    quote_style = ParagraphStyle(
        "QuoteWP", parent=base, leftIndent=1.2 * cm, textColor=colors.HexColor("#555555"),
        borderColor=colors.HexColor("#cccccc"), borderWidth=0.5, borderPadding=6,
    )
    caption_style = ParagraphStyle("CaptionWP", parent=base, fontSize=8, alignment=TA_CENTER,
                                   textColor=colors.HexColor("#666666"))
    meta_style = ParagraphStyle("MetaWP", parent=base, fontSize=9,
                                textColor=colors.HexColor("#555555"))

    def esc(text: str) -> str:
        return (
            html_module.escape(text or "")
            .replace("\n", "<br/>")
            .replace("&lt;b&gt;", "<b>")
        )

    story: List[Any] = []
    title_style = ParagraphStyle("TitleWP", parent=styles["Title"], fontName=_font_for(post.title, fonts),
                                 fontSize=20, leading=26, spaceAfter=10)
    story.append(Paragraph(esc(post.title or "(sin título)"), title_style))
    meta_parts = [f"Fecha: {esc(post.date or 'N/A')}"]
    if post.modified:
        meta_parts.append(f"Modificado: {esc(post.modified)}")
    if post.author:
        meta_parts.append(f"Autor: {esc(post.author)}")
    story.append(Paragraph(" &nbsp;|&nbsp; ".join(meta_parts), meta_style))
    if post.url:
        story.append(Paragraph(f'<link href="{esc(post.url)}" color="blue">{esc(post.url)}</link>', meta_style))
    if post.categories:
        story.append(Paragraph("Categorías: " + esc(", ".join(post.categories)), meta_style))
    if post.tags:
        story.append(Paragraph("Etiquetas: " + esc(", ".join(post.tags)), meta_style))
    if post.excerpt:
        story.append(Paragraph(f"<i>{esc(post.excerpt)}</i>", meta_style))
    story.append(Spacer(1, 12))

    for block in blocks:
        if block.kind.startswith("h"):
            st = hstyles.get(block.kind, hstyles["h2"])
            story.append(Paragraph(esc(block.text), ParagraphStyle(
                f"dyn{len(story)}", parent=st, fontName=_font_for(block.text, fonts))))
        elif block.kind in ("p", "li", "oli", "quote", "pre"):
            text = esc(block.text)
            if block.kind == "li":
                text = "• " + text
            elif block.kind == "oli":
                text = f"{block.number or '1'}. " + text
            st = quote_style if block.kind == "quote" else base
            story.append(Paragraph(text, ParagraphStyle(
                f"dyn{len(story)}", parent=st, fontName=_font_for(block.text, fonts))))
        elif block.kind == "hr":
            story.append(Spacer(1, 6))
        elif block.kind == "image":
            data = download_image(block.url, session, timeout, img_cache)
            if data:
                try:
                    img = Image(BytesIO(data))
                    max_w = 16 * cm
                    max_h = 20 * cm
                    ratio = min(max_w / img.imageWidth, max_h / img.imageHeight, 1.0)
                    img.drawWidth = img.imageWidth * ratio
                    img.drawHeight = img.imageHeight * ratio
                    group = [img]
                    if block.text:
                        group.append(Paragraph(esc(block.text), caption_style))
                    story.append(KeepTogether(group))
                except Exception as exc:
                    LOG.debug("No se pudo insertar imagen en PDF %s: %s", block.url, exc)
                    story.append(Paragraph(f"[Imagen: {esc(block.url)}]", base))
            else:
                story.append(Paragraph(f"[Imagen no disponible: {esc(block.url)}]", meta_style))

    def footer(canvas: Any, doc: Any) -> None:
        canvas.saveState()
        canvas.setFont("Helvetica", 8)
        canvas.setFillColor(colors.HexColor("#777777"))
        canvas.drawString(2 * cm, 1.2 * cm, post.title[:70])
        canvas.drawRightString(A4[0] - 2 * cm, 1.2 * cm, f"Página {doc.page}")
        canvas.restoreState()

    doc = BaseDocTemplate(
        str(output), pagesize=A4,
        leftMargin=2 * cm, rightMargin=2 * cm, topMargin=2 * cm, bottomMargin=2 * cm,
        title=post.title, author=post.author or "wp_posts_export",
        subject=f"Entrada WordPress: {post.url}",
    )
    frame = Frame(doc.leftMargin, doc.bottomMargin, doc.width, doc.height, id="main")
    doc.addPageTemplates([PageTemplate(id="all", frames=[frame], onPage=footer)])
    doc.build(story)


# --------------------------------------------------------------------------- #
# Orquestación
# --------------------------------------------------------------------------- #
def export_posts(posts: Sequence[Post], args: argparse.Namespace) -> int:
    out_dir = Path(args.output).expanduser().resolve()
    out_dir.mkdir(parents=True, exist_ok=True)
    formats = {f.lower().lstrip(".") for f in args.formats}
    invalid = formats - {"pdf", "docx"}
    if invalid:
        raise ValueError(f"Formatos no soportados: {', '.join(sorted(invalid))} (usa pdf, docx)")

    fonts: Dict[str, str] = {}
    for key, path in (
        ("regular", args.font),
        ("cjk", args.font_cjk),
        ("cyrillic", args.font_cyrillic),
        ("arabic", args.font_arabic),
    ):
        if path and Path(path).expanduser().is_file():
            fonts[key] = str(Path(path).expanduser())
        elif path:
            LOG.warning("Fuente %s no encontrada: %s", key, path)
    if "regular" not in fonts:
        for candidato in (
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/TTF/DejaVuSans.ttf",
            "/usr/share/fonts/dejavu/DejaVuSans.ttf",
        ):
            if Path(candidato).is_file():
                fonts["regular"] = candidato
                LOG.debug("Fuente Unicode automática: %s", candidato)
                break
    session = requests.Session()
    img_cache: Dict[str, Optional[bytes]] = {}
    ok = 0
    failures: List[Tuple[str, str]] = []

    for idx, post in enumerate(posts, 1):
        LOG.info("[%s/%s] %s", idx, len(posts), post.title[:70])
        html, _ = clean_html(post.html, post.url or args.site)
        blocks = html_to_blocks(html)
        for fmt in sorted(formats):
            target = out_dir / f"{post.safe_filename}.{fmt}"
            try:
                if fmt == "docx":
                    write_docx(post, blocks, target, img_cache, session, args.timeout)
                else:
                    write_pdf(post, blocks, target, img_cache, session, fonts, args.timeout)
                LOG.info("  -> %s (%s bytes)", target.name, target.stat().st_size)
                ok += 1
            except Exception as exc:
                LOG.exception("  -> ERROR al generar %s: %s", target.name, exc)
                failures.append((target.name, str(exc)))

    if args.manifest:
        manifest = out_dir / "manifest.tsv"
        with manifest.open("w", encoding="utf-8") as fh:
            fh.write("id\ttitle\tdate\turl\tstatus\n")
            for p in posts:
                fh.write(
                    f"{p.post_id}\t{p.title.replace(chr(9), ' ')}\t{p.date}\t{p.url}\t{p.status}\n"
                )
        LOG.info("Manifest: %s", manifest)

    LOG.info("Resumen: %s archivos generados, %s errores", ok, len(failures))
    for name, err in failures:
        LOG.error("  %s: %s", name, err)
    return 1 if failures else 0


def build_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(
        description="Exporta todas las entradas de un blog WordPress a PDF y/o DOCX.",
        formatter_class=argparse.ArgumentDefaultsHelpFormatter,
    )
    p.add_argument("--site", "-s", required=True, help="URL del blog (WordPress.com o autoalojado)")
    p.add_argument(
        "--source", choices=("auto", "wordpress_com", "self_hosted"), default="auto",
        help="Forzar tipo de fuente; 'auto' detecta automáticamente",
    )
    p.add_argument("--formats", "-f", nargs="+", default=["pdf", "docx"], help="Formatos a generar")
    p.add_argument("--output", "-o", default="export", help="Directorio de salida")
    p.add_argument("--per-page", type=int, default=DEFAULT_PER_PAGE, help="Entradas por petición (máx. 100)")
    p.add_argument("--limit", type=int, default=0, help="Limitar número de entradas (0 = todas)")
    p.add_argument("--after", help="Solo entradas posteriores a ISO8601 (ej. 2024-01-01T00:00:00)")
    p.add_argument("--before", help="Solo entradas anteriores a ISO8601")
    p.add_argument("--status", help="Filtrar estado (publish, draft, private...). Requiere autenticación")
    p.add_argument("--token", help="Token OAuth/Bearer para blogs privados, borradores o WordPress.com")
    p.add_argument("--username", help="Usuario (autoalojado) para autenticación básica")
    p.add_argument("--password", help="Contraseña de aplicación (autoalojado); usa --password-env para evitar el historial") 
    p.add_argument("--password-env", default="WP_APP_PASSWORD", help="Variable de entorno con la contraseña de aplicación")
    p.add_argument("--delay", type=float, default=DEFAULT_DELAY, help="Pausa entre páginas (segundos)")
    p.add_argument("--timeout", type=int, default=DEFAULT_TIMEOUT, help="Timeout HTTP (segundos)")
    p.add_argument("--manifest", action="store_true", help="Escribir manifest.tsv con el índice")
    p.add_argument("--font", default="", help="Ruta a TTF para texto Unicode (ej. DejaVuSans.ttf)")
    p.add_argument("--font-cjk", default="", help="Ruta a TTF para chino/japonés/coreano")
    p.add_argument("--font-cyrillic", default="", help="Ruta a TTF para cirílico")
    p.add_argument("--font-arabic", default="", help="Ruta a TTF para árabe")
    p.add_argument("--verbose", "-v", action="store_true", help="Logging detallado")
    p.add_argument("--version", action="version", version=f"%(prog)s {VERSION}")
    return p


def main(argv: Optional[Sequence[str]] = None) -> int:
    args = build_parser().parse_args(argv)
    logging.basicConfig(
        level=logging.DEBUG if args.verbose else logging.INFO,
        format="%(asctime)s %(levelname)s %(message)s",
        datefmt="%H:%M:%S",
    )
    args.per_page = max(1, min(args.per_page, 100))

    session = requests.Session()
    if args.token:
        session.headers["Authorization"] = f"Bearer {args.token}"
    password = args.password or os.environ.get(args.password_env or "", "")
    if args.username and password:
        session.auth = (args.username, password)
    elif args.username and not password:
        LOG.warning("Se indicó --username pero no hay contraseña (--password o $%s)", args.password_env)

    try:
        if args.source == "auto":
            source, api_base = detect_source(args.site, session, args.timeout)
        elif args.source == "wordpress_com":
            host = urlparse(args.site if "//" in args.site else f"https://{args.site}").netloc
            source, api_base = "wordpress_com", f"https://public-api.wordpress.com/wp/v2/sites/{host}"
        else:
            site = args.site.strip().rstrip("/")
            source, api_base = "self_hosted", f"{site}/wp-json/wp/v2"
        LOG.info("Fuente detectada: %s -> %s", source, api_base)

        fetcher = fetch_posts_wordpress_com if source == "wordpress_com" else fetch_posts_self_hosted
        posts = fetcher(api_base, session, args)
        if not posts:
            LOG.warning("No se encontraron entradas que exportar")
            return 0
        return export_posts(posts, args)
    except (ApiError, RuntimeError, ValueError) as exc:
        LOG.error("%s", exc)
        return 2
    except KeyboardInterrupt:
        LOG.warning("Interrumpido por el usuario")
        return 130


if __name__ == "__main__":
    raise SystemExit(main())
