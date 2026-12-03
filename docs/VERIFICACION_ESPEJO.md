# Verificación del espejo GitHub ↔ GitLab

Este documento registra las comprobaciones realizadas para garantizar que el
repositorio se mantiene sincronizado en ambas direcciones.

## Comprobaciones

| Fecha (UTC) | Dirección | Resultado |
|---|---|---|
| 2026-12-03 | GitHub → GitLab | Pendiente de registrar |
| 2026-12-03 | GitLab → GitHub | Pendiente de registrar |

## Cómo comprobar manualmente

```bash
git ls-remote https://github.com/BENDER35/wp-posts-export.git main
git ls-remote https://gitlab.com/BENDER_5000/wp-posts-export.git main
```

Ambos comandos deben devolver el mismo SHA. Los workflows encargados son:

- `.github/workflows/mirror.yml` (GitHub Actions)
- `.gitlab-ci.yml` (GitLab CI)
- `scripts/mirror_sync.sh` (sincronización manual)

## Historial de automatizaciones

- GitHub Actions ejecuta el espejo en cada `push` a `main`, cada 6 horas y
  manualmente.
- GitLab CI ejecuta el espejo tras las pruebas en cada `push` a `main`, en
  pipelines programados y manualmente.
- Los commits de sincronización llevan `[skip ci]` para evitar bucles.
