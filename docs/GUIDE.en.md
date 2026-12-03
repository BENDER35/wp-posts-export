# Step-by-step guide · WP Posts Export

[Español](GUIA_DIDACTICA.es.md) · **English** · [Asturianu](GUIA_DIDACTICA.ast.md)

This guide walks you from zero to saving every post of a WordPress blog as
PDF and DOCX, whether the blog is free, paid, on a custom domain or
self-hosted.

---

## Contents

1. [What you need](#1-what-you-need)
2. [Step-by-step install](#2-step-by-step-install)
3. [First export](#3-first-export)
4. [Understanding the output](#4-understanding-the-output)
5. [Filters and formats](#5-filters-and-formats)
6. [Private blogs and drafts](#6-private-blogs-and-drafts)
7. [Languages and Unicode fonts](#7-languages-and-unicode-fonts)
8. [Scheduled exports](#8-scheduled-exports)
9. [How it works internally](#9-how-it-works-internally)
10. [Troubleshooting](#10-troubleshooting)
11. [Security and privacy](#11-security-and-privacy)
12. [Tests and verification](#12-tests-and-verification)
13. [GitHub ↔ GitLab mirror](#13-github--gitlab-mirror)
14. [FAQ](#14-faq)

---

## 1. What you need

- A computer with **Python 3.10 or newer**.
- An Internet connection.
- The **blog URL**. Examples:
  - Free WordPress.com: `https://myblog.wordpress.com`
  - Paid WordPress.com with a custom domain: `https://myblog.com`
  - Self-hosted: `https://myblog.com` or `https://myblog.com/blog`
- Optional: an OAuth token or application password for private blogs or drafts.

> **Do not want to install Python?** Use the self-contained Windows build.
> Download the `win-x64` ZIP from the releases page and follow the
> [Windows guide](WINDOWS.en.md). Both versions accept the same options.

Check Python:

```bash
python3 --version
```

If the command is missing, install Python from <https://www.python.org/downloads/>
or with your system package manager.

---

## 2. Step-by-step install

### 2.1. Get the project

```bash
git clone https://github.com/BENDER35/wp-posts-export.git
cd wp-posts-export
```

Without Git, download the ZIP from the releases page and extract it.

### 2.2. Create a virtual environment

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

The prompt shows `(.venv)` when the environment is active.

### 2.3. Install dependencies

```bash
pip install -r requirements.txt
```

Dependencies: `requests`, `beautifulsoup4`, `lxml`, `reportlab`,
`python-docx` and `Pillow`.

### 2.4. Verify the install

```bash
python -m unittest discover -s tests -v
```

You should see `OK`. These tests do not need Internet access.

### 2.5. Alternative: Windows build without installing anything

If you are on Windows and prefer not to install Python, download
`wp-posts-export-v1.1.0-win-x64.zip` from the
[releases page](https://github.com/BENDER35/wp-posts-export/releases), extract
it, and run `WpPostsExport.exe` from PowerShell:

```powershell
.\WpPostsExport.exe --site https://en.blog.wordpress.com --output export
```

The ZIP is self-contained: it bundles the .NET runtime and needs no
installation. See [WINDOWS.en.md](WINDOWS.en.md) for details.

---

## 3. First export

### 3.1. WordPress.com (free or paid)

```bash
python wp_posts_export.py --site https://en.blog.wordpress.com --output export
```

The script detects WordPress.com, queries the public API, walks every page and
creates one PDF and one DOCX per post.

> In the Windows build, replace `python wp_posts_export.py` with
> `.\WpPostsExport.exe`. Every other option is identical.

### 3.2. Self-hosted blog

```bash
python wp_posts_export.py --site https://wordpress.org/news --output export
```

It first tries `https://wordpress.org/news/wp-json/wp/v2/posts`. Works with
blogs installed in subdirectories too.

### 3.3. Watch the progress

Use `-v` to log every HTTP request and image:

```bash
python wp_posts_export.py -s https://my-blog.com -o export -v
```

Typical output:

```
INFO Source detected: self_hosted -> https://my-blog.com/wp-json/wp/v2
INFO Page 1/12: 100 posts (running total: 100)
INFO [1/248] My first post
INFO   -> 123-My_first_post.pdf (24512 bytes)
```

---

## 4. Understanding the output

Each post produces two files:

```
export/
├── 123-My_first_post.pdf
├── 123-My_first_post.docx
├── 124-Another_post.pdf
├── 124-Another_post.docx
└── manifest.tsv          # only with --manifest
```

- The filename starts with the **post ID** so it is unique and sortable.
- The PDF includes title, date, author, URL, categories, tags, excerpt, body,
  images and a numbered footer.
- The DOCX uses Word styles (Title, Heading, List, Quote) and real hyperlinks.
- `manifest.tsv` is a table with `id`, `title`, `date`, `url`, `status`,
  readable in Excel, LibreOffice or any text editor.

---

## 5. Filters and formats

### One format only

```bash
python wp_posts_export.py -s https://my-blog.com -f pdf
python wp_posts_export.py -s https://my-blog.com -f docx
```

### By date

Dates use ISO 8601 and are filtered server-side.

```bash
python wp_posts_export.py -s https://my-blog.com \
    --after 2024-01-01T00:00:00 --before 2025-01-01T00:00:00
```

### Limit a test run

```bash
python wp_posts_export.py -s https://my-blog.com --limit 3 -o test
```

`--limit 0` (the default) means **all posts**.

### Page size

```bash
python wp_posts_export.py -s https://my-blog.com --per-page 50
```

The usual API maximum is 100. On slow servers, lower it and use `--delay 1`.

---

## 6. Private blogs and drafts

Without authentication only public content is exported. For the rest:

### 6.1. Self-hosted: application password

1. In WordPress go to **Users → Profile**.
2. Scroll to **Application Passwords**.
3. Create one, e.g. `export-pdf`, and copy the value.
4. Export:

```bash
export WP_APP_PASSWORD='abcd efgh ijkl mnop'
python wp_posts_export.py -s https://my-blog.com \
    -u my_user --status draft,publish -o private
```

The script uses HTTP Basic auth. Keep the password out of shell history; that
is why it is read from `WP_APP_PASSWORD`.

### 6.2. WordPress.com: OAuth token

WordPress.com requires an OAuth token with read access to the blog. Get one
from the WordPress.com developer console or the official app. Then:

```bash
export WP_TOKEN='your_token'
python wp_posts_export.py -s https://myblog.wordpress.com \
    --token "$WP_TOKEN" --status draft -o drafts
```

> A WordPress.com token does not work on a self-hosted blog, and a self-hosted
> application password does not work on WordPress.com.

### 6.3. Available statuses

`publish`, `future`, `draft`, `pending`, `private`. Combine several on
self-hosted blogs with commas: `--status draft,publish`.

---

## 7. Languages and Unicode fonts

ReportLab's built-in fonts cover Latin but not Cyrillic, Greek, Arabic or CJK.
The script automatically tries `DejaVuSans.ttf` when installed.

To be explicit:

```bash
# Debian/Ubuntu
sudo apt install fonts-dejavu

# macOS with Homebrew
brew install --cask font-dejavu-sans

# Export with the font
python wp_posts_export.py -s https://my-blog.com \
    --font /usr/share/fonts/truetype/dejavu/DejaVuSans.ttf
```

Specific fonts:

```bash
python wp_posts_export.py -s https://my-blog.com \
    --font /path/DejaVuSans.ttf \
    --font-cjk /path/NotoSansCJK-Regular.ttc \
    --font-cyrillic /path/DejaVuSans.ttf \
    --font-arabic /path/NotoNaskhArabic-Regular.ttf
```

If a font is missing, the script warns and falls back to the default font.

On Windows, system fonts live in `C:\Windows\Fonts`. For example:

```powershell
.\WpPostsExport.exe -s https://my-blog.com `
    --font-cyrillic "C:\Windows\Fonts\segoeui.ttf"
```

---

## 8. Scheduled exports

### Linux/macOS with cron

Example: every Monday at 03:00, save to `~/backups/blog`.

```cron
0 3 * * 1 cd /home/user/wp-posts-export && .venv/bin/python wp_posts_export.py -s https://my-blog.com -o /home/user/backups/blog >> /home/user/backups/blog.log 2>&1
```

### Windows Task Scheduler

With the Python version:

- Program: `C:\path\wp-posts-export\.venv\Scripts\python.exe`
- Arguments: `wp_posts_export.py -s https://my-blog.com -o C:\backups\blog`
- Start in: `C:\path\wp-posts-export`

With the self-contained Windows build:

- Program: `C:\path\wp-posts-export\WpPostsExport.exe`
- Arguments: `--site https://my-blog.com --output C:\backups\blog`
- Start in: `C:\path\wp-posts-export`

### With Docker (optional)

```bash
docker run --rm -v "$PWD/export:/app/export" -w /app python:3.12-slim \
  bash -c "pip install -r requirements.txt && python wp_posts_export.py -s https://my-blog.com -o export"
```

---

## 9. How it works internally

```
Blog URL
   │
   ▼
┌──────────────────────┐
│ Source detection     │
│  · .wordpress.com?   │
│  · /wp-json/...?     │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│ Paginated REST API   │
│  number/offset  or   │
│  per_page/page       │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│ Normalization        │
│  title, dates,       │
│  terms, HTML         │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│ Cleanup + images     │
└──────────┬───────────┘
           ▼
     PDF / DOCX / TSV
```

Key points:

- **Detection**: custom domains try the self-hosted API first, then the
  WordPress.com API. This prevents misclassifying a self-hosted blog.
- **Pagination**: uses `X-WP-TotalPages` headers or response size to stop.
- **Retries**: 429 and 5xx responses retry with exponential backoff.
- **Terms**: categories and tags arrive as IDs; the script resolves them to
  names with cached extra requests.
- **Images**: downloaded once and reused across the PDF and DOCX of the same
  post.
- **Engines**: the Python version renders PDF with ReportLab and DOCX with
  python-docx. The Windows/.NET version uses QuestPDF and the Open XML SDK, but
  follows the same pipeline and produces equivalent documents.

---

## 10. Troubleshooting

| Symptom | Likely cause | Fix |
|---|---|---|
| `Could not detect a WordPress API` | Wrong URL, disabled API or firewall | Open `https://YOUR_BLOG/wp-json/wp/v2/posts` in a browser |
| `HTTP 401` or `403` | Private blog or restricted API | Use `--username`/`--password-env` or `--token` |
| `HTTP 404` | Different API path or blog in a subfolder | Try the full URL with `/blog`, or `--source self_hosted` |
| `HTTP 429` | Too many requests | Add `--delay 2` and lower `--per-page` |
| PDF missing accents or showing boxes | Font lacks glyphs | Use `--font DejaVuSans.ttf` |
| PDF missing images | WebP/AVIF image or protected URL | Install Pillow; check `-v` for the warning |
| DOCX will not open | Interrupted generation | Delete the file and rerun |
| Missing posts | Active filters or limit | Check `--after`, `--before`, `--limit`, `--status` |
| `Missing dependencies` | Virtualenv not active | Activate `.venv` and run `pip install -r requirements.txt` |
| Windows: `WpPostsExport.exe is not recognized` | Wrong folder or missing `.\` | Run `.\WpPostsExport.exe` or use the full path |
| Windows: SmartScreen blocks the `.exe` | New unsigned executable | Verify the source and choose "Run anyway" |
| Windows: the `.exe` will not start | Only the executable was moved | Keep it next to the DLLs and the `LatoFont` folder |

Tip: always run a small `--limit 2 -v` test before a large export.

---

## 11. Security and privacy

- The script only contacts the specified blog and its image URLs. It sends no
  data to third parties.
- Credentials are read from environment variables (`WP_APP_PASSWORD`) or
  `--token`; they are not written to disk.
- Never commit tokens. `.gitignore` excludes `.env` and `export/`.
- Remember that exported PDFs and DOCX files contain the full blog content.
- Application passwords can be revoked at any time from WordPress.

---

## 12. Tests and verification

### Automated tests

```bash
# Python version
python -m unittest discover -s tests -v

# .NET version
dotnet test dotnet/WpPostsExport.Tests/WpPostsExport.Tests.csproj -c Release
```

They cover:

- API field parsing,
- HTML cleanup and image extraction,
- ordered and unordered lists,
- pagination for both API types,
- real PDF (`%PDF`) and DOCX (`PK`) generation,
- `manifest.tsv`.

### Recommended manual test

```bash
# WordPress.com
python wp_posts_export.py -s https://en.blog.wordpress.com --limit 2 -o /tmp/wp1

# Self-hosted
python wp_posts_export.py -s https://wordpress.org/news --limit 2 -o /tmp/wp2

# Check content
pdftotext /tmp/wp1/*.pdf - | head
unzip -l /tmp/wp1/*.docx | grep media
```

During this project's verification, PDFs and DOCX files were generated for
recent posts with images, and both text and images were confirmed present.

---

## 13. GitHub ↔ GitLab mirror

The repository is published on GitHub and mirrored to GitLab. Synchronization
is bidirectional and automatic:

- **GitHub → GitLab**: `.github/workflows/mirror.yml`.
- **GitLab → GitHub**: `.gitlab-ci.yml`.
- **Manual**: `scripts/mirror_sync.sh`.

### Setup (maintainers only)

1. Create a GitLab token with the `write_repository` scope and store it as the
   `GITLAB_TOKEN` secret on GitHub:

   ```bash
   gh secret set GITLAB_TOKEN
   ```

2. Create a GitHub token with the `repo` scope and store it as the masked
   `GITHUB_TOKEN` CI/CD variable on GitLab (Settings → CI/CD → Variables).

3. Workflows run on every `push`, every 6 hours and manually. They fetch,
   merge when the other remote is ahead, and push. Sync commits include
   `[skip ci]` to avoid loops.

4. Verify:

   ```bash
   git ls-remote https://github.com/BENDER35/wp-posts-export.git main
   git ls-remote https://gitlab.com/BENDER_5000/wp-posts-export.git main
   ```

   Both should show the same commit after a few minutes.

---

## 14. FAQ

**Does it work with free WordPress.com?**
Yes. The public API exposes published posts on both free and paid plans.

**Do I need Python?**
Not if you use the Windows build: the `win-x64` ZIP is self-contained. Python is
only required for the cross-platform version or to run its tests.

**What about a custom domain on WordPress.com?**
Yes. The script recognizes the domain and uses the WordPress.com API.

**Does it export pages too?**
No, only posts. Pages are a separate content type.

**Are comments included?**
No. The comments API is separate and out of scope.

**Can I export only some categories?**
The current version filters by date, status and limit. You can add filters by
editing `params` in the script or calling the API directly.

**Are embedded videos lost?**
Iframes are removed for security. Images are included.

**Can I use it commercially?**
Yes, the MIT license allows it. Respect the rights of the blog content.

**Where are the releases?**
At <https://github.com/BENDER35/wp-posts-export/releases>, including the source
ZIP, the documentation and the self-contained `win-x64` Windows ZIP.
