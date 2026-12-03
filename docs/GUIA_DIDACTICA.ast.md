# Guía didáutica · WP Posts Export

[Español](GUIA_DIDACTICA.es.md) · [English](GUIDE.en.md) · **Asturianu**

Esta guía esplica, dende cero, cómo instalar y usar el script pa guardar
toles entraes d'un blog WordPress en PDF y DOCX, anque'l blog seya gratuitu,
de pagu, con dominiu propiu o autoalloxáu.

---

## Índiz

1. [Qué necesites](#1-qué-necesites)
2. [Instalación pasu a pasu](#2-instalación-pasu-a-pasu)
3. [Primer esportación](#3-primer-esportación)
4. [Entender la salida](#4-entender-la-salida)
5. [Filtros y formatos](#5-filtros-y-formatos)
6. [Blogs privaos y borradores](#6-blogs-privaos-y-borradores)
7. [Idiomes y fontes Unicode](#7-idiomes-y-fontes-unicode)
8. [Automatizar esportaciones](#8-automatizar-esportaciones)
9. [Cómo funciona per dientro](#9-cómo-funciona-per-dientro)
10. [Solución de problemes](#10-solución-de-problemes)
11. [Seguridá y privacidá](#11-seguridá-y-privacidá)
12. [Pruebes y verificación](#12-pruebes-y-verificación)
13. [Espeyu GitHub ↔ GitLab](#13-espeyu-github--gitlab)
14. [Entrugues frecuentes](#14-entrugues-frecuentes)

---

## 1. Qué necesites

- Un ordenador con **Python 3.10 o superior**.
- Conexón a Internet.
- La **URL del blog**. Exemplos:
  - WordPress.com gratuitu: `https://miblog.wordpress.com`
  - WordPress.com de pagu con dominiu propiu: `https://miblog.com`
  - Autoalloxáu: `https://miblog.com` o `https://miblog.com/blog`
- Opcional: token o contraseña d'aplicación si'l blog ye priváu o quies
  incluyir borradores.

> **¿Nun quies instalar Python?** Usa la versión Windows autocontenida.
> Descarga'l ZIP `win-x64` dende la páxina de releases y sigue la
> [guía de Windows](WINDOWS.ast.md). Les dos versiones acepten les mesmes
> opciones.

Comprueba la versión de Python:

```bash
python3 --version
```

Si'l comandu nun existe, instala Python dende <https://www.python.org/downloads/>
o col xestor de paquetes del to sistema.

---

## 2. Instalación pasu a pasu

### 2.1. Descargar el proyecto

```bash
git clone https://github.com/BENDER35/wp-posts-export.git
cd wp-posts-export
```

Si nun tienes Git, descarga'l ZIP dende la páxina de releases y descomprimilu.

### 2.2. Crear un entornu virtual

Linux / macOS:

```bash
python3 -m venv .venv
source .venv/bin/activate
```

Windows (PowerShell):

```powershell
py -m venv .venv
.venv\Scripts\Activate.ps1
```

El prompt amuesa `(.venv)` cuando l'entornu ta activu.

### 2.3. Instalar dependencies

```bash
pip install -r requirements.txt
```

Dependencies: `requests`, `beautifulsoup4`, `lxml`, `reportlab`,
`python-docx` y `Pillow`.

### 2.4. Comprobar que funciona

```bash
python -m unittest discover -s tests -v
```

Tienes de ver `OK` al final. Estes pruebes nun necesiten Internet.

### 2.5. Alternativa: versión Windows ensin instalar nada

Si tas en Windows y prefieres nun instalar Python, descarga
`wp-posts-export-v1.1.0-win-x64.zip` dende les
[releases](https://github.com/BENDER35/wp-posts-export/releases),
descomprímilu y executa `WpPostsExport.exe` dende PowerShell:

```powershell
.\WpPostsExport.exe --site https://en.blog.wordpress.com --output export
```

El ZIP ye autoconteníu: inclúi'l runtime de .NET y nun necesita instalación.
La guía detallada ta en [WINDOWS.ast.md](WINDOWS.ast.md).

---

## 3. Primer esportación

### 3.1. Blog WordPress.com (gratuitu o de pagu)

```bash
python wp_posts_export.py --site https://en.blog.wordpress.com --output export
```

El script detecta que ye WordPress.com, consulta la API pública, recorre toles
páxines y xenera un PDF y un DOCX por entrada.

> Na versión Windows, troca `python wp_posts_export.py` por
> `.\WpPostsExport.exe`. El restu d'opciones ye idénticu.

### 3.2. Blog autoalloxáu

```bash
python wp_posts_export.py --site https://wordpress.org/news --output export
```

El script prueba primero `https://wordpress.org/news/wp-json/wp/v2/posts`.
Si respuende, usa esa API. Tamién funciona con blogs en subcarpetes.

### 3.3. Ver el progresu

Con `-v` amuésase cada petición HTTP y cada imaxe:

```bash
python wp_posts_export.py -s https://mi-blog.com -o export -v
```

Salida típica:

```
INFO Fonte detectada: self_hosted -> https://mi-blog.com/wp-json/wp/v2
INFO Páxina 1/12: 100 entraes (total acumuláu: 100)
INFO [1/248] La mio primer entrada
INFO   -> 123-La_mio_primer_entrada.pdf (24512 bytes)
```

---

## 4. Entender la salida

Por cada entrada créanse dos ficheros:

```
export/
├── 123-La_mio_primer_entrada.pdf
├── 123-La_mio_primer_entrada.docx
├── 124-Otra_entrada.pdf
├── 124-Otra_entrada.docx
└── manifest.tsv          # solo con --manifest
```

- El nome entama pol **ID** de la entrada pa que seya únicu y ordenable.
- El PDF inclúi títulu, data, autor, URL, categoríes, etiquetes, estractu,
  cuerpu, imáxenes y pie de páxina con numberación.
- El DOCX usa estilos de Word (Títulu, Encabezáu, Llista, Cita) ya
  hiperenllaces reales.
- `manifest.tsv` ye una tabla con `id`, `title`, `date`, `url`, `status`.
  Ábrese con Excel, LibreOffice o cualquier editor de testu.

---

## 5. Filtros y formatos

### Solo un formatu

```bash
python wp_posts_export.py -s https://mi-blog.com -f pdf
python wp_posts_export.py -s https://mi-blog.com -f docx
```

### Por dates

Les dates usen ISO 8601. El filtru aplícase nel servidor.

```bash
python wp_posts_export.py -s https://mi-blog.com \
    --after 2024-01-01T00:00:00 --before 2025-01-01T00:00:00
```

### Llendar una prueba

```bash
python wp_posts_export.py -s https://mi-blog.com --limit 3 -o prueba
```

`--limit 0` (valor por defeutu) significa **toes**.

### Cambiar el tamañu de páxina

```bash
python wp_posts_export.py -s https://mi-blog.com --per-page 50
```

El máximu habitual de la API ye 100. Si'l to servidor ye lentu, baxa esti
valor y usa `--delay 1`.

---

## 6. Blogs privaos y borradores

Ensin autenticación solo s'esporta conteníu públicu. Pal restu:

### 6.1. Autoalloxáu: contraseña d'aplicación

1. En WordPress ve a **Usuarios → Perfil**.
2. Baxa hasta **Contraseñes d'aplicación**.
3. Crea una, por exemplu `export-pdf`, y copia'l valor.
4. Esporta:

```bash
export WP_APP_PASSWORD='abcd efgh ijkl mnop'
python wp_posts_export.py -s https://mi-blog.com \
    -u mi_usuariu --status draft,publish -o priváu
```

El script usa autenticación básica HTTP. Nun escribas la contraseña nel
historial del shell: por eso se llee de `WP_APP_PASSWORD`.

### 6.2. WordPress.com: token OAuth

WordPress.com requier un token OAuth con permisos de llectura del blog.
Pues obtener dende la consola de desarrolladores de WordPress.com o cola app
oficial. Depués:

```bash
export WP_TOKEN='el_to_token'
python wp_posts_export.py -s https://miblog.wordpress.com \
    --token "$WP_TOKEN" --status draft -o borradores
```

> Importante: un token de WordPress.com nun sirve pa un blog autoalloxáu, y
> una contraseña d'aplicación d'un blog autoalloxáu nun sirve pa WordPress.com.

### 6.3. Estaos disponibles

`publish`, `future`, `draft`, `pending`, `private`. Pues combinar varios n'un
blog autoalloxáu con comes: `--status draft,publish`.

---

## 7. Idiomes y fontes Unicode

ReportLab inclúi fontes básiques que cubren llatín, pero non cirílicu, griegu,
árabe nin CJK. El script intenta usar automáticamente `DejaVuSans.ttf` si ta
instalada.

Pa asegurarte:

```bash
# Debian/Ubuntu
sudo apt install fonts-dejavu

# macOS con Homebrew
brew install --cask font-dejavu-sans

# Esportar indicando la fonte
python wp_posts_export.py -s https://mi-blog.com \
    --font /usr/share/fonts/truetype/dejavu/DejaVuSans.ttf
```

Fontes específiques:

```bash
python wp_posts_export.py -s https://mi-blog.com \
    --font /ruta/DejaVuSans.ttf \
    --font-cjk /ruta/NotoSansCJK-Regular.ttc \
    --font-cyrillic /ruta/DejaVuSans.ttf \
    --font-arabic /ruta/NotoNaskhArabic-Regular.ttf
```

Si una fonte nun existe, el script avisa y sigui cola fonte por defeutu.

En Windows, les fontes del sistema tán en `C:\Windows\Fonts`. Por exemplu:

```powershell
.\WpPostsExport.exe -s https://mi-blog.com `
    --font-cyrillic "C:\Windows\Fonts\segoeui.ttf"
```

---

## 8. Automatizar esportaciones

### Linux/macOS con cron

Exemplo: cada llunes a les 03:00, guardar en `~/backups/blog`.

```cron
0 3 * * 1 cd /home/usuariu/wp-posts-export && .venv/bin/python wp_posts_export.py -s https://mi-blog.com -o /home/usuariu/backups/blog >> /home/usuariu/backups/blog.log 2>&1
```

### Windows col Programador de xeres

Cola versión Python:

- Programa: `C:\ruta\wp-posts-export\.venv\Scripts\python.exe`
- Argumentos: `wp_posts_export.py -s https://mi-blog.com -o C:\backups\blog`
- Entamar en: `C:\ruta\wp-posts-export`

Cola versión Windows autocontenida:

- Programa: `C:\ruta\wp-posts-export\WpPostsExport.exe`
- Argumentos: `--site https://mi-blog.com --output C:\backups\blog`
- Entamar en: `C:\ruta\wp-posts-export`

### Con Docker (opcional)

```bash
docker run --rm -v "$PWD/export:/app/export" -w /app python:3.12-slim \
  bash -c "pip install -r requirements.txt && python wp_posts_export.py -s https://mi-blog.com -o export"
```

---

## 9. Cómo funciona per dientro

```
URL del blog
     │
     ▼
┌──────────────────────┐
│ Detección de fonte   │
│  · ¿.wordpress.com?  │
│  · ¿/wp-json/...?    │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│ API REST páxinada    │
│  number/offset  o    │
│  per_page/page       │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│ Normalización        │
│  títulu, dates,      │
│  términos, HTML      │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│ Llimpieza + imáxenes │
└──────────┬───────────┘
           ▼
     PDF / DOCX / TSV
```

Puntos clave:

- **Detección**: pa dominios propios primero se prueba la API autoalloxada;
  si nun existe, se consulta la API de WordPress.com. Asina s'evita confundir
  un blog autoalloxáu con ún de WordPress.com.
- **Páxinación**: úsense cabeceres `X-WP-TotalPages` o'l tamañu de la
  respuesta pa saber cuándo parar.
- **Reintentos**: errores 429 y 5xx reinténtense con espera exponencial.
- **Términos**: les categoríes y etiquetes lleguen como IDs; el script
  resuélveles a nomes con peticiones adicionales y caché.
- **Imáxenes**: descárguense una vez y reutilícense ente PDF y DOCX de la
  mesma entrada.
- **Motores**: la versión Python xenera PDF con ReportLab y DOCX con
  python-docx. La versión Windows/.NET usa QuestPDF y Open XML SDK, pero sigue
  el mesmu fluxu y produz documentos equivalentes.

---

## 10. Solución de problemes

| Síntoma | Causa probable | Solución |
|---|---|---|
| `Nun se pudo detectar una API WordPress` | URL incorrecta, API desactivada o firewall | Comprueba `https://TU_BLOG/wp-json/wp/v2/posts` nel navegador |
| `HTTP 401` o `403` | Blog priváu o API restrinxida | Usa `--username`/`--password-env` o `--token` |
| `HTTP 404` | Ruta d'API distinta o blog en subcarpeta | Prueba la URL completa con `/blog` o `--source self_hosted` |
| `HTTP 429` | Demasiaes peticiones | Amiesta `--delay 2` y baxa `--per-page` |
| PDF ensin acentos o con cuadros | Fonte ensin glifos | Usa `--font DejaVuSans.ttf` |
| PDF ensin imáxenes | Imaxe WebP/AVIF o URL protexida | Instala Pillow; revisa `-v` pal avisu |
| DOCX nun abre | Xeneración interrumpida | Borra'l ficheru y vuelve executar |
| Faltan entraes | Filtros activos o llímite | Revisa `--after`, `--before`, `--limit` y `--status` |
| `Falten dependencies` | Entornu virtual non activáu | Activa `.venv` y executa `pip install -r requirements.txt` |
| Windows: «nun se reconoz WpPostsExport.exe» | Nun tas na carpeta o falta `.\` | Usa `.\WpPostsExport.exe` o la ruta completa |
| Windows: SmartScreen bloquia'l `.exe` | Executable nuevu ensin roblu | Verifica l'orixe y escueye «Executar de toles formes» |
| Windows: el `.exe` nun arranca | Movióse solo l'executable | Caltenlu xunto a les DLL y la carpeta `LatoFont` |

Conseyu: executa siempre una prueba pequeña con `--limit 2 -v` enantes d'una
esportación grande.

---

## 11. Seguridá y privacidá

- El script solo unvia peticiones al blog indicáu y a les URLs de les sos
  imáxenes. Nun unvia datos a terceros.
- Les credenciales lléense de variables d'entornu (`WP_APP_PASSWORD`) o de
  `--token`; nun se guarden en discu.
- Nun xubes tokens al repositoriu. `.gitignore` esclúi `.env` y `export/`.
- Si compartes los PDF/DOCX, recuerda que contienen el conteníu completu del
  blog.
- Les contraseñes d'aplicación puen revocase en cualquier momentu dende
  WordPress.

---

## 12. Pruebes y verificación

### Pruebes automátiques

```bash
# Versión Python
python -m unittest discover -s tests -v

# Versión .NET
dotnet test dotnet/WpPostsExport.Tests/WpPostsExport.Tests.csproj -c Release
```

Cubren:

- llectura de campos de la API,
- llimpieza d'HTML y estracción d'imáxenes,
- llistes ordenaes y non ordenaes,
- páxinación de dambos tipos d'API,
- xeneración real de PDF (`%PDF`) y DOCX (`PK`),
- `manifest.tsv`.

### Prueba manual recomendada

```bash
# WordPress.com
python wp_posts_export.py -s https://en.blog.wordpress.com --limit 2 -o /tmp/wp1

# Autoalloxáu
python wp_posts_export.py -s https://wordpress.org/news --limit 2 -o /tmp/wp2

# Comprobar conteníu
pdftotext /tmp/wp1/*.pdf - | head
unzip -l /tmp/wp1/*.docx | grep media
```

Na verificación d'esti proyecto xeneráronse PDF y DOCX pa entraes recientes
con imáxenes, y comprobóse que'l testu y les imáxenes taben presentes.

---

## 13. Espeyu GitHub ↔ GitLab

El repositoriu publicar en GitHub y replícase en GitLab. La sincronización ye
bidireccional y automática:

- **GitHub → GitLab**: workflow `.github/workflows/mirror.yml`.
- **GitLab → GitHub**: pipeline `.gitlab-ci.yml`.
- **Manual**: `scripts/mirror_sync.sh`.

### Configuración (solo mantenedores)

1. Crea un token de GitLab con permisu `write_repository` y guárdalu como
   secretu `GITLAB_TOKEN` en GitHub:

   ```bash
   gh secret set GITLAB_TOKEN
   ```

2. Crea un token de GitHub con permisu `repo` y guárdalu como variable
   `GITHUB_TOKEN` en GitLab (Settings → CI/CD → Variables, enmascarada).

3. Los workflows execútense en cada `push`, cada 6 hores y manualmente.
   Faen `fetch`, fusionen si l'otru remotu va por delantre y empuxen. Los
   commits de sincronización lleven `[skip ci]` pa evitar bucles.

4. Verificación:

   ```bash
   git ls-remote https://github.com/BENDER35/wp-posts-export.git main
   git ls-remote https://gitlab.com/BENDER_5000/wp-posts-export.git main
   ```

   Dambos deben amosar el mesmu commit tres unos minutos.

---

## 14. Entrugues frecuentes

**¿Funciona cola versión gratuita de WordPress.com?**
Sí. La API pública permite lleer les entraes publicaes de blogs gratuítos y de
pagu.

**¿Necesito Python?**
Non si uses la versión Windows: el ZIP `win-x64` ye autoconteníu. Python solo
ye necesario pa la versión multiplataforma o pa executar les sos pruebes.

**¿Y con un dominiu propiu en WordPress.com?**
Sí. El script detecta'l dominiu y usa la API de WordPress.com.

**¿Descarga tamién les páxines?**
Non, solo entraes (`posts`). Les páxines (`pages`) son otru tipu de conteníu.

**¿Inclúi comentarios?**
Non. La API de comentarios ye independiente y nun forma parte d'esta
ferramienta.

**¿Puedo esportar solo unes categoríes?**
La versión actual filtra por data, estáu y llímite. Pues amestar filtros
editando `params` nel script o usando la API directamente.

**¿Piérdense los vídeos incrustaos?**
Los `iframe` desaníciense por seguridá. Les imáxenes sí s'inclúin.

**¿Puedo usalu comercialmente?**
Sí, la llicencia MIT permitir. Respeta los derechos del conteníu del blog.

**¿Ónde tán les releases?**
En <https://github.com/BENDER35/wp-posts-export/releases>, col ZIP del códigu,
la documentación y el ZIP autoconteníu `win-x64` pa Windows.
