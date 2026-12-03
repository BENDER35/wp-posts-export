# Changelog

Todas las versiones notables de este proyecto se documentan aquí.
El formato sigue [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/)
y el versionado [SemVer](https://semver.org/lang/es/).

## [1.1.0] - 2026-12-03

### Añadido

- Versión nativa para Windows en .NET 10, autocontenida para `win-x64`.
- Exportación a PDF con QuestPDF y a DOCX con Open XML SDK.
- Detección automática de WordPress.com, dominios propios y autoalojados en la
  versión .NET, con paginación, reintentos y filtros equivalentes a Python.
- Descarga e incrustación de imágenes, hipervínculos y manifiesto `manifest.tsv`
  en la versión .NET.
- Proyecto de pruebas xUnit con paginación simulada y generación real de
  PDF/DOCX.
- Empaquetado del ZIP de Windows en el workflow de release.
- Guías de Windows en español, inglés y asturiano.
- Integración continua de .NET en GitHub Actions y GitLab CI.

### Cambiado

- Versión unificada del proyecto a `1.1.0` en Python, .NET y documentación.
- Las pruebas de GitHub y GitLab ejecutan ahora las dos implementaciones.

## [1.0.0] - 2026-12-03

### Añadido

- Exportación de todas las entradas de WordPress a PDF y DOCX.
- Detección automática de WordPress.com (gratuito o de pago) y autoalojado.
- Paginación completa con reintentos y control de tasa.
- Filtros por fecha, estado y límite de entradas.
- Limpieza de HTML, listas, tablas, citas, código e imágenes.
- Descarga e incrustación de imágenes en PDF y DOCX.
- Soporte Unicode mediante fuentes TTF.
- Autenticación con token OAuth o contraseña de aplicación.
- `manifest.tsv` opcional.
- Documentación y guía didáctica en español, inglés y asturiano.
- Pruebas unitarias y de integración de generación de documentos.
- Espejo automático bidireccional GitHub ↔ GitLab.
- Workflow de release con ZIP adjunto.
