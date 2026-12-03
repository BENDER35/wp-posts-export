# WP Posts Export · PDF & DOCX

[![Tests](https://github.com/BENDER35/wp-posts-export/actions/workflows/tests.yml/badge.svg)](https://github.com/BENDER35/wp-posts-export/actions/workflows/tests.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

[Español](README.md) · **English** · [Asturianu](README.ast.md)

Export **every post** from a WordPress blog to **PDF** and/or **DOCX**.
Works with **WordPress.com (free or paid)**, custom domains hosted on
WordPress.com, and **self-hosted** WordPress.org sites. No plugins or server
access required: it uses the blog's public REST API.

> Step-by-step guide: **[docs/GUIDE.en.md](docs/GUIDE.en.md)**

---

## Features

- Automatic blog-type detection (WordPress.com or self-hosted).
- Full pagination: downloads **all** posts, not just the first page.
- Date, status and result-limit filters.
- HTML cleanup: removes scripts, iframes and styles; keeps headings,
  paragraphs, lists, quotes, tables, code and **images**.
- Images downloaded and embedded in both PDF and DOCX.
- PDF with metadata header, page footer, links and Unicode support
  (Spanish, Cyrillic, etc. via TTF fonts).
- DOCX with Word styles, real hyperlinks and images.
- Optional `manifest.tsv` index of exported posts.
- Authentication for private blogs or drafts (OAuth token or application
  password).
- No browser, Pandoc, LibreOffice or wkhtmltopdf dependency.

## Quick start

Requirements: Python 3.10 or newer and Git.

```bash
git clone https://github.com/BENDER35/wp-posts-export.git
cd wp-posts-export
python3 -m venv .venv
source .venv/bin/activate        # Windows: .venv\Scripts\activate
pip install -r requirements.txt

# WordPress.com free or paid
python wp_posts_export.py --site https://en.blog.wordpress.com --output export

# Self-hosted blog
python wp_posts_export.py --site https://wordpress.org/news --output export
```

Files land in `export/`: one PDF and one DOCX per post.

## Usage examples

```bash
# PDF only, all posts
python wp_posts_export.py -s https://my-blog.com -f pdf -o output

# DOCX only, posts from 2025
python wp_posts_export.py -s https://my-blog.com -f docx \
    --after 2025-01-01T00:00:00 --before 2026-01-01T00:00:00

# Try 5 posts and write the index
python wp_posts_export.py -s https://my-blog.com --limit 5 --manifest

# Private self-hosted blog (WordPress application password)
export WP_APP_PASSWORD='abcd efgh ijkl mnop'
python wp_posts_export.py -s https://my-blog.com -u my_user \
    --status draft,publish -o private

# Private WordPress.com blog or drafts (OAuth token)
python wp_posts_export.py -s https://my-blog.wordpress.com --token "$WP_TOKEN" \
    --status draft -o drafts

# Custom Unicode font for PDF
python wp_posts_export.py -s https://my-blog.com \
    --font /usr/share/fonts/truetype/dejavu/DejaVuSans.ttf
```

Main options (`--help` shows all):

| Option | Description |
|---|---|
| `--site`, `-s` | Blog URL (required) |
| `--formats`, `-f` | `pdf`, `docx` or both (default: both) |
| `--output`, `-o` | Output folder (default: `export`) |
| `--limit` | Maximum number of posts (0 = all) |
| `--after` / `--before` | ISO 8601 date filters |
| `--status` | `publish`, `draft`, `private`… (requires auth) |
| `--per-page` | Posts per request (max 100) |
| `--manifest` | Write `manifest.tsv` |
| `--token` | OAuth/Bearer token |
| `--username` / `--password-env` | Self-hosted basic auth |
| `--font` | TTF font for Unicode PDFs |
| `--verbose`, `-v` | Verbose logging |

## How it works

1. **Detects** whether the site is WordPress.com or self-hosted.
2. **Paginates** the REST API (`/wp/v2/posts`, `number`/`offset` or
   `per_page`/`page`) with retries and rate-limit handling.
3. **Normalizes** each post: title, date, author, categories, tags, excerpt
   and HTML content.
4. **Cleans** the HTML and downloads images.
5. **Renders** PDF with ReportLab and DOCX with python-docx.

## Limits and notes

- Only content exposed by the REST API is exported. Without authentication,
  drafts, private posts and paywalled content are unavailable.
- Password-protected posts are not included.
- Comments are not part of the export.
- WordPress.com may rate-limit requests; the script retries with backoff.
- For non-Latin scripts in PDF, install a suitable TTF font and pass it with
  `--font` (plus `--font-cjk`, `--font-cyrillic` or `--font-arabic` as needed).
- Use `--delay` if your server enforces strict rate limits.

## Tests

```bash
python -m unittest discover -s tests -v
```

Tests cover pagination, HTML cleanup, lists and real PDF/DOCX generation.
Real exports were also validated against `en.blog.wordpress.com` and
`wordpress.org/news`.

## Mirror and synchronization

- GitHub (primary): <https://github.com/BENDER35/wp-posts-export>
- GitLab (mirror): <https://gitlab.com/BENDER_5000/wp-posts-export>

Synchronization is **automatic and bidirectional** through GitHub Actions and
GitLab CI (`.github/workflows/mirror.yml` and `.gitlab-ci.yml`), plus a manual
`scripts/mirror_sync.sh` helper. See the guide for setup details.

## Changelog

See [CHANGELOG.md](CHANGELOG.md) for release notes.

## License

MIT © 2026 BENDER35. See [LICENSE](LICENSE).
