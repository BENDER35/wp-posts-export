# Windows Guide · WP Posts Export (.NET)

[Español](WINDOWS.es.md) · **English** · [Asturianu](WINDOWS.ast.md)

This guide covers the **native Windows build** of WP Posts Export. It is a
self-contained executable: **no Python, .NET runtime, LibreOffice or other
software is required**.

> A cross-platform Python version is also available; see the
> [step-by-step guide](GUIDE.en.md).

---

## 1. Download

1. Open the releases page:
   <https://github.com/BENDER35/wp-posts-export/releases>
2. Download `wp-posts-export-v1.1.0-win-x64.zip`.
3. Right-click the ZIP and choose **Extract All**.
4. Extract it to a folder such as `C:\Users\your_user\wp-posts-export`.

You will see `WpPostsExport.exe` plus a number of DLL files and support
folders. **Do not move the `.exe` out of its folder**: it needs the
accompanying files.

> The published build targets **64-bit Windows** (Windows 10 or 11).

## 2. Open a terminal in the folder

In File Explorer, open the extracted folder, click the address bar, type
`powershell` and press Enter. Or use:

```powershell
cd "C:\Users\your_user\wp-posts-export"
```

Check that the executable runs:

```powershell
.\WpPostsExport.exe --version
```

It should print `WpPostsExport 1.1.0`.

If Windows SmartScreen shows a warning, choose **More info** → **Run anyway**.
The executable is not digitally signed.

## 3. First export

```powershell
# Free or paid WordPress.com
.\WpPostsExport.exe --site https://en.blog.wordpress.com --output export

# Self-hosted blog
.\WpPostsExport.exe --site https://wordpress.org/news --output export
```

Files land in the `export` folder: one PDF and one DOCX per post. The first run
may take a few seconds: it detects the blog type, walks every page and
downloads images.

For a quick trial without downloading everything:

```powershell
.\WpPostsExport.exe --site https://wordpress.org/news --limit 3 --manifest
```

## 4. Useful examples

```powershell
# PDF only
.\WpPostsExport.exe -s https://my-blog.com -f pdf -o output

# DOCX only, 2025 posts
.\WpPostsExport.exe -s https://my-blog.com -f docx `
    --after 2025-01-01T00:00:00 --before 2026-01-01T00:00:00

# Try 5 posts and write the manifest.tsv index
.\WpPostsExport.exe -s https://my-blog.com --limit 5 --manifest

# Change the delay between pages (seconds)
.\WpPostsExport.exe -s https://my-blog.com --delay 0.5
```

In PowerShell the line-continuation character is the backtick `` ` ``. You can
also write the whole command on a single line.

## 5. Main options

`.\WpPostsExport.exe --help` shows every option.

| Option | Description |
|---|---|
| `--site`, `-s` | Blog URL (required) |
| `--source` | `auto` (default), `wordpress_com` or `self_hosted` |
| `--formats`, `-f` | `pdf`, `docx` or both (default: both) |
| `--output`, `-o` | Output folder (default: `export`) |
| `--limit` | Maximum number of posts (0 = all) |
| `--after` / `--before` | ISO 8601 date filters |
| `--status` | `publish`, `draft`, `private`… (requires auth) |
| `--per-page` | Posts per request (max 100) |
| `--manifest` | Write `manifest.tsv` |
| `--token` | OAuth/Bearer token |
| `--username` | Self-hosted basic-auth user |
| `--password-env` | Environment variable holding the application password |
| `--font` | TTF font for Unicode PDFs |
| `--font-cjk`, `--font-cyrillic`, `--font-arabic` | Script-specific fonts |
| `--delay` | Delay between pages (default 0.2 s) |
| `--timeout` | HTTP timeout (default 30 s) |
| `--verbose`, `-v` | Verbose logging |
| `--version` | Show version |
| `--help`, `-h` | Show help |

## 6. Private blogs and drafts

### 6.1. Self-hosted: application password

In WordPress go to **Users → Profile → Application Passwords**, create one and
copy it. Then, in PowerShell:

```powershell
$env:WP_APP_PASSWORD = "abcd efgh ijkl mnop"
.\WpPostsExport.exe -s https://my-blog.com -u my_user `
    --status draft,publish -o private
```

The password is read from the environment variable and does not end up in your
command history. `--password` exists as a direct alternative, but avoid it when
possible.

### 6.2. WordPress.com: OAuth token

```powershell
$env:WP_TOKEN = "your_token"
.\WpPostsExport.exe -s https://myblog.wordpress.com --token $env:WP_TOKEN `
    --status draft -o drafts
```

Without authentication only public content is exported. Password-protected
posts and comments are not part of the export.

## 7. Fonts and special characters

The PDF embeds a Unicode font (Lato) covering Spanish, English and most Latin
scripts. For other alphabets, point to a Windows TTF font:

```powershell
# Cyrillic
.\WpPostsExport.exe -s https://my-blog.com `
    --font-cyrillic "C:\Windows\Fonts\segoeui.ttf"

# Chinese, Japanese or Korean
.\WpPostsExport.exe -s https://my-blog.com `
    --font-cjk "C:\Windows\Fonts\msyh.ttc"

# Arabic
.\WpPostsExport.exe -s https://my-blog.com `
    --font-arabic "C:\Windows\Fonts\segoeui.ttf"
```

Use `--font` to change the main font. DOCX uses Word's normal fonts and needs no
extra setup.

## 8. Where the files go

- One `.pdf` and/or `.docx` per post.
- `manifest.tsv` when `--manifest` is used (opens in Excel or Notepad).
- File names include the ID and title: `123-My_post.pdf`.
- Running the export again overwrites files with the same name.

## 9. Build from source

You only need this if you want to modify the program. The published release is
already compiled.

Requirements: [.NET SDK 10](https://dotnet.microsoft.com/download) and Git.

```powershell
git clone https://github.com/BENDER35/wp-posts-export.git
cd wp-posts-export\dotnet

# Build
dotnet build WpPostsExport\WpPostsExport.csproj -c Release

# Run the tests
dotnet test WpPostsExport.Tests\WpPostsExport.Tests.csproj -c Release

# Produce a self-contained Windows x64 folder
dotnet publish WpPostsExport\WpPostsExport.csproj -c Release `
    -r win-x64 --self-contained true -p:PublishSingleFile=false `
    -p:DebugType=None -p:DebugSymbols=false -o publish\win-x64
```

The result is in `dotnet\publish\win-x64`. That folder is what gets zipped for
the release.

## 10. Troubleshooting

**"WpPostsExport.exe is not recognized"**
Make sure you are in the right folder and run `.\WpPostsExport.exe`.

**SmartScreen or antivirus blocks the executable**
This is common for new unsigned executables. Verify that you downloaded it from
the official releases page and choose to run it anyway.

**401 or 403 error**
The blog requires authentication. Use `--token` or `--username` with
`--password-env`. Check that the application password is valid.

**404 or "could not detect a WordPress API"**
Check the URL. If the blog lives in a subfolder, include it:
`https://example.com/blog`. As a last resort, force `--source`.

**Missing glyphs or boxes in the PDF**
Pass a TTF font that contains those characters with `--font`, `--font-cjk`,
`--font-cyrillic` or `--font-arabic`.

**It stops on one post**
The program continues with the remaining posts and prints an error summary. Try
increasing `--timeout` or lowering `--per-page`.

**WordPress.com rate limits**
Increase `--delay` (for example, `--delay 1`) and retry.

## 11. Differences from the Python version

| | Windows (.NET) | Python |
|---|---|---|
| Installation | Unzip the release | Python + dependencies |
| Formats | PDF and DOCX | PDF and DOCX |
| PDF engine | QuestPDF/Skia | ReportLab |
| DOCX engine | Open XML SDK | python-docx |
| Self-contained | Yes | No |
| Same options | Yes | Yes |

Both versions use the same REST API, filters and produce equivalent documents.
The .NET build is recommended on Windows when you do not want to install Python.

## 12. Verification

The Windows build is compiled and tested automatically on every change. Tests
cover API detection, pagination, HTML cleanup, real PDF/DOCX generation with
images, and the manifest. Full exports have also been validated against
`en.blog.wordpress.com` and `wordpress.org/news`.
