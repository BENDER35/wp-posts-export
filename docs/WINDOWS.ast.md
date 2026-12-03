# Guía de Windows · WP Posts Export (.NET)

[Español](WINDOWS.es.md) · [English](WINDOWS.en.md) · **Asturianu**

Esta guía esplica cómo usar la **versión nativa pa Windows** de WP Posts
Export. Ye un executable autoconteníu: **nun necesita Python, .NET, LibreOffice
nin nengún otru programa instaláu**.

> Tamién esiste la versión Python, multiplataforma, documentada na
> [guía didáutica](GUIA_DIDACTICA.ast.md).

---

## 1. Descargar

1. Abre la páxina de releases:
   <https://github.com/BENDER35/wp-posts-export/releases>
2. Descarga `wp-posts-export-v1.1.0-win-x64.zip`.
3. Fai clic derechu nel ZIP y escueye **Extract All**.
4. Descomprimilu nuna carpeta, por exemplu
   `C:\Users\to_usuariu\wp-posts-export`.

Dientro vas ver `WpPostsExport.exe` y delles DLL y carpetes d'apoyu. **Nun
muevas el `.exe` fuera de la so carpeta**: necesita los ficheros que lu
acompañen.

> La versión publicada ye pa **Windows de 64 bits** (Windows 10 o 11).

## 2. Abrir una terminal na carpeta

Nel Esplorador de ficheros, abre la carpeta descomprimida, fai clic na barra
d'empiezos, escribe `powershell` y pulsa Enter. Tamién pues usar:

```powershell
cd "C:\Users\to_usuariu\wp-posts-export"
```

Comprueba que l'executable respuende:

```powershell
.\WpPostsExport.exe --version
```

Tien d'amosar `WpPostsExport 1.1.0`.

Si Windows SmartScreen amuesa un avisu, escueye **More info** →
**Run anyway**. L'executable nun ta robláu dixitalmente.

## 3. Primer esportación

```powershell
# WordPress.com gratuitu o de pagu
.\WpPostsExport.exe --site https://en.blog.wordpress.com --output export

# Blog autoalloxáu
.\WpPostsExport.exe --site https://wordpress.org/news --output export
```

Los ficheros apaecen na carpeta `export`: un PDF y un DOCX por entrada. La
primer vez pue tardar unos segundos: el programa detecta'l tipu de blog,
recorre toles páxines y descarga les imáxenes.

Pa probar rápido ensin descargar too:

```powershell
.\WpPostsExport.exe --site https://wordpress.org/news --limit 3 --manifest
```

## 4. Exemplos útiles

```powershell
# Solo PDF
.\WpPostsExport.exe -s https://mi-blog.com -f pdf -o salida

# Solo DOCX, entraes de 2025
.\WpPostsExport.exe -s https://mi-blog.com -f docx `
    --after 2025-01-01T00:00:00 --before 2026-01-01T00:00:00

# Probar 5 entraes y guardar l'índiz manifest.tsv
.\WpPostsExport.exe -s https://mi-blog.com --limit 5 --manifest

# Cambiar la pausa ente páxines (segundos)
.\WpPostsExport.exe -s https://mi-blog.com --delay 0.5
```

En PowerShell, el calter de continuación de llinia ye l'acentu grave
`` ` ``. Tamién pues escribir tol comandu nuna sola llinia.

## 5. Opciones principales

`.\WpPostsExport.exe --help` amuesa toles opciones.

| Opción | Descripción |
|---|---|
| `--site`, `-s` | URL del blog (obligatoria) |
| `--source` | `auto` (por defeutu), `wordpress_com` o `self_hosted` |
| `--formats`, `-f` | `pdf`, `docx` o dambos (por defeutu dambos) |
| `--output`, `-o` | Carpeta de salida (por defeutu `export`) |
| `--limit` | Númberu máximu d'entraes (0 = toes) |
| `--after` / `--before` | Filtru de dates ISO 8601 |
| `--status` | `publish`, `draft`, `private`… (requier autenticación) |
| `--per-page` | Entraes por petición (máx. 100) |
| `--manifest` | Xenera `manifest.tsv` col índiz |
| `--token` | Token OAuth/Bearer |
| `--username` | Usuariu pa autenticación básica autoalloxada |
| `--password-env` | Variable d'entornu cola contraseña d'aplicación |
| `--font` | Fonte TTF pa Unicode en PDF |
| `--font-cjk`, `--font-cyrillic`, `--font-arabic` | Fontes pa escritures concretes |
| `--delay` | Pausa ente páxines (por defeutu 0,2 s) |
| `--timeout` | Tiempu máximu por petición (por defeutu 30 s) |
| `--verbose`, `-v` | Rexistru detalláu |
| `--version` | Amuesa la versión |
| `--help`, `-h` | Amuesa l'ayuda |

## 6. Blogs privaos y borradores

### 6.1. Autoalloxáu: contraseña d'aplicación

En WordPress, entra en **Usuarios → Perfil → Contraseñas de aplicación**, crea
una y guárdala. Depués, en PowerShell:

```powershell
$env:WP_APP_PASSWORD = "abcd efgh ijkl mnop"
.\WpPostsExport.exe -s https://mi-blog.com -u mi_usuariu `
    --status draft,publish -o priváu
```

La contraseña lleese de la variable d'entornu y nun queda nel historial de
comandos. Si prefieres pasala directamente, esiste `--password`, pero
aconséyase evitar esa opción.

### 6.2. WordPress.com: token OAuth

```powershell
$env:WP_TOKEN = "el_to_token"
.\WpPostsExport.exe -s https://miblog.wordpress.com --token $env:WP_TOKEN `
    --status draft -o borradores
```

Ensin autenticación solo s'esporta'l conteníu público. Les entraes protexíes
por contraseña y los comentarios nun formen parte de la esportación.

## 7. Fontes y caráuteres especiales

El PDF inclúi una fonte Unicode integrada (Lato) que cubre asturianu, español,
inglés y la mayoría de llingües con alfabetu llatín. Pa otros alfabetos, indica
una fonte TTF de Windows:

```powershell
# Cirílicu
.\WpPostsExport.exe -s https://mi-blog.com `
    --font-cyrillic "C:\Windows\Fonts\segoeui.ttf"

# Chinu, xaponés o coreanu
.\WpPostsExport.exe -s https://mi-blog.com `
    --font-cjk "C:\Windows\Fonts\msyh.ttc"

# Árabe
.\WpPostsExport.exe -s https://mi-blog.com `
    --font-arabic "C:\Windows\Fonts\segoeui.ttf"
```

Pues usar `--font` pa cambiar la fonte principal. El DOCX usa les fontes
habituales de Word y nun necesita esta configuración.

## 8. Ónde queden los ficheros

- Un `.pdf` y/o `.docx` por entrada.
- `manifest.tsv` si uses `--manifest` (ábrese con Excel o'l Bloc de notes).
- Los nomes inclúin el ID y el títulu: `123-Mi_entrada.pdf`.
- Si vuelves esportar, los ficheros col mesmu nome sobrescríbense.

## 9. Compilar dende'l códigu fonte

Solo necesites esto si quies modificar el programa. La versión publicada yá
vien compilada.

Requisitos: [.NET SDK 10](https://dotnet.microsoft.com/download) y Git.

```powershell
git clone https://github.com/BENDER35/wp-posts-export.git
cd wp-posts-export\dotnet

# Compilar
dotnet build WpPostsExport\WpPostsExport.csproj -c Release

# Executar les pruebes
dotnet test WpPostsExport.Tests\WpPostsExport.Tests.csproj -c Release

# Xenerar una carpeta autocontenida pa Windows x64
dotnet publish WpPostsExport\WpPostsExport.csproj -c Release `
    -r win-x64 --self-contained true -p:PublishSingleFile=false `
    -p:DebugType=None -p:DebugSymbols=false -o publish\win-x64
```

El resultáu queda en `dotnet\publish\win-x64`. Esa carpeta ye la que se
comprime nel ZIP de release.

## 10. Solución de problemes

**«Nun s'alcuentra WpPostsExport.exe»**
Asegúrate de tar na carpeta correcta y escribe `.\WpPostsExport.exe`.

**SmartScreen o l'antivirus bloquien l'executable**
Ye habitual n'executables nuevos ensin roblu. Verifica que lo descargasti de la
páxina oficial de releases y escueye executar de toles formes.

**Error 401 o 403**
El blog requier autenticación. Usa `--token` o `--username` con
`--password-env`. Comprueba que la contraseña d'aplicación seya válida.

**Error 404 o «nun se pudo detectar una API WordPress»**
Comprueba la URL. Si'l blog ta nuna subcarpeta, inclúila:
`https://exemplo.com/blog`. Como últimu recursu, fuercia `--source`.

**El PDF amuesa caráuteres vacíos o cuadros**
Indica una fonte TTF que contenga esos caráuteres con `--font`, `--font-cjk`,
`--font-cyrillic` o `--font-arabic`.

**Detiénse nuna entrada**
El programa sigue coles demás y amuesa un resume d'errores. Prueba a xubir
`--timeout` o baxar `--per-page`.

**WordPress.com llenda les peticiones**
Aumenta `--delay` (por exemplu, `--delay 1`) y vuelve intentalo.

## 11. Diferencies cola versión Python

| | Windows (.NET) | Python |
|---|---|---|
| Instalación | Descomprimir el ZIP | Python + dependencies |
| Formatos | PDF y DOCX | PDF y DOCX |
| PDF | QuestPDF/Skia | ReportLab |
| DOCX | Open XML SDK | python-docx |
| Autoconteníu | Sí | Non |
| Mesmes opciones | Sí | Sí |

Les dos versiones usen la mesma API REST, los mesmos filtros y producen
documentos equivalentes. La versión .NET ye la recomendada en Windows si nun
quies instalar Python.

## 12. Verificación

La versión Windows compílase y pruébase automáticamente en cada cambiu. Les
pruebes cubren detección d'API, páxinación, llimpieza d'HTML, xeneración real de
PDF y DOCX con imáxenes, y el manifiestu. Tamién se probó la esportación
completa contra `en.blog.wordpress.com` y `wordpress.org/news`.
