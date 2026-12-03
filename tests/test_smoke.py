#!/usr/bin/env python3
"""Pruebas de humo para wp_posts_export.py (sin depender de una red externa).

Ejecutar: python3 -m unittest discover -s tests -v
"""
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import wp_posts_export as wpe  # noqa: E402


class DummyResponse:
    def __init__(self, data, headers=None, status=200, text="", content=b"", ctype="application/json"):
        self._data = data
        self.headers = headers or {}
        self.status_code = status
        self.text = text
        self.content = content or (str(data).encode() if data is not None else b"{}")

    def json(self):
        return self._data

    def raise_for_status(self):
        if self.status_code >= 400:
            raise RuntimeError(f"HTTP {self.status_code}")


class DummySession:
    def __init__(self, responses):
        self.responses = list(responses)
        self.headers = {}
        self.calls = []

    def get(self, url, **kwargs):
        self.calls.append((url, kwargs.get("params", {})))
        return self.responses.pop(0)


class ParseTests(unittest.TestCase):
    def test_field_rendered(self):
        self.assertEqual(wpe._field({"title": {"rendered": "Hola"}}, "title"), "Hola")
        self.assertEqual(wpe._field({"title": "Mundo"}, "title"), "Mundo")
        self.assertEqual(wpe._field({}, "title"), "")

    def test_clean_html_removes_scripts_and_keeps_images(self):
        html = '<p>Hola <b>mundo</b></p><script>alert(1)</script><img src="/a.png" alt="foto">'
        cleaned, urls = wpe.clean_html(html, "https://example.com/post/")
        self.assertNotIn("alert", cleaned)
        self.assertIn("<b>mundo</b>", cleaned)
        self.assertEqual(urls, ["https://example.com/a.png"])

    def test_html_to_blocks(self):
        html = "<h2>Título</h2><p>Un párrafo.</p><ul><li>Uno</li><li>Dos</li></ul>"
        blocks = wpe.html_to_blocks(html)
        kinds = [b.kind for b in blocks]
        self.assertIn("h2", kinds)
        self.assertIn("li", kinds)
        self.assertEqual(sum(1 for b in blocks if b.kind == "li"), 2)

    def test_html_to_blocks_ordered_list_and_table(self):
        html = "<ol><li>Primero</li><li>Segundo</li></ol><table><tr><th>A</th><th>B</th></tr></table>"
        blocks = wpe.html_to_blocks(html)
        self.assertEqual([b.kind for b in blocks if b.kind == "oli"], ["oli", "oli"])
        self.assertEqual([b.number for b in blocks if b.kind == "oli"], ["1", "2"])
        self.assertTrue(any("A | B" in b.text for b in blocks))

    def test_strip_html_handles_escaped_markup(self):
        self.assertEqual(wpe.strip_html("&lt;p&gt;Hola &amp;amp; adiós&lt;/p&gt;"), "Hola & adiós")
        self.assertEqual(wpe.strip_html("<p>Hola <b>mundo</b></p>"), "Hola mundo")


class ApiTests(unittest.TestCase):
    def test_fetch_self_hosted_paginates_and_stops(self):
        import argparse

        r1 = DummyResponse(
            [{"id": 1, "title": {"rendered": "Uno"}, "link": "https://b/1", "content": {"rendered": "<p>A</p>"}}],
            headers={"X-WP-TotalPages": "2"},
        )
        r2 = DummyResponse(
            [{"id": 2, "title": {"rendered": "Dos"}, "link": "https://b/2", "content": {"rendered": "<p>B</p>"}}],
            headers={"X-WP-TotalPages": "2"},
        )
        session = DummySession([r1, r2])
        args = argparse.Namespace(
            per_page=1, limit=0, status="", after="", before="", timeout=5, delay=0
        )
        posts = wpe.fetch_posts_self_hosted("https://b/wp-json/wp/v2", session, args)
        self.assertEqual([p.post_id for p in posts], [1, 2])
        self.assertEqual([c[1]["page"] for c in session.calls], [1, 2])

    def test_fetch_wordpress_com_offsets(self):
        import argparse

        make = lambda i: {
            "ID": i,
            "title": f"Entrada {i}",
            "URL": f"https://blog/{i}",
            "content": "<p>x</p>",
        }
        r1 = DummyResponse([make(1), make(2)])
        r2 = DummyResponse([make(3)])
        session = DummySession([r1, r2])
        args = argparse.Namespace(
            per_page=2, limit=0, status="", after="", before="", timeout=5, delay=0
        )
        posts = wpe.fetch_posts_wordpress_com(
            "https://public-api.wordpress.com/wp/v2/sites/blog", session, args
        )
        self.assertEqual([p.post_id for p in posts], [1, 2, 3])
        self.assertEqual([c[1]["offset"] for c in session.calls], [0, 2])


class ExportTests(unittest.TestCase):
    def test_generates_pdf_and_docx(self):
        import argparse

        post = wpe.Post(
            post_id=99,
            title="Prueba de exportación",
            url="https://example.com/prueba",
            date="2026-01-01T00:00:00",
            modified="2026-01-02T00:00:00",
            status="publish",
            excerpt="Resumen corto",
            html="<h2>Encabezado</h2><p>Texto de prueba con imágenes omitidas.</p><ul><li>Uno</li></ul>",
        )
        args = argparse.Namespace(
            output=tempfile.mkdtemp(),
            formats=["pdf", "docx"],
            font="", font_cjk="", font_cyrillic="", font_arabic="",
            timeout=5, manifest=True, site="https://example.com",
        )
        blocks = wpe.html_to_blocks(wpe.clean_html(post.html, post.url)[0])
        rc = wpe.export_posts([post], args)
        self.assertEqual(rc, 0)
        out = Path(args.output)
        pdf = out / f"{post.safe_filename}.pdf"
        docx = out / f"{post.safe_filename}.docx"
        self.assertTrue(pdf.exists() and pdf.stat().st_size > 500)
        self.assertTrue(docx.exists() and docx.stat().st_size > 500)
        self.assertTrue((out / "manifest.tsv").exists())
        self.assertEqual(pdf.read_bytes()[:4], b"%PDF")
        self.assertEqual(docx.read_bytes()[:2], b"PK")


if __name__ == "__main__":
    unittest.main()
