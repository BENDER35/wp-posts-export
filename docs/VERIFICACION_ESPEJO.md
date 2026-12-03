# Verificación del espejo GitHub ↔ GitLab

Este documento registra las comprobaciones realizadas para garantizar que el
repositorio se mantiene sincronizado en ambas direcciones.

## Comprobaciones

| Fecha (UTC) | Dirección | Commit | Resultado |
|---|---|---|---|
| 2026-12-03 10:00 | GitHub → GitLab | `d76c4dd` | ✅ Mismo SHA en ambos remotos |
| 2026-12-03 10:02 | GitLab → GitHub | `f4c2333` | ✅ Mismo SHA en ambos remotos |

## Historial de ejecuciones

| Plataforma | Ejecución | Resultado |
|---|---|---|
| GitHub Actions (Tests) | run `47081605000` | ✅ |
| GitHub Actions (Mirror) | run `47081605105` | ✅ |
| GitLab CI (test) | pipeline `3147688939` | ✅ |
| GitLab CI (mirror) | pipeline `3147688939` | ✅ |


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
