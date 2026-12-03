#!/usr/bin/env bash
# Sincroniza la rama main entre los remotos `origin` (GitHub) y `gitlab`.
#
# Uso:
#   scripts/mirror_sync.sh            # sincroniza y empuja
#   scripts/mirror_sync.sh --dry-run  # solo muestra lo que haría
#
# Requisitos: un clon con ambos remotos configurados y credenciales con
# permiso de escritura (por ejemplo, tokens en las URLs de los remotos).
set -euo pipefail

BRANCH="${BRANCH:-main}"
GITHUB_REMOTE="${GITHUB_REMOTE:-origin}"
GITLAB_REMOTE="${GITLAB_REMOTE:-gitlab}"
DRY_RUN=0

for arg in "$@"; do
  case "$arg" in
    --dry-run) DRY_RUN=1 ;;
    -h|--help)
      sed -n '2,10p' "$0"
      exit 0
      ;;
    *)
      echo "Opción desconocida: $arg" >&2
      exit 2
      ;;
  esac
done

cd "$(git rev-parse --show-toplevel)"

git config user.name >/dev/null 2>&1 || git config user.name "mirror-sync"
git config user.email >/dev/null 2>&1 || git config user.email "mirror-sync@localhost"

echo "Rama: $BRANCH"
echo "Remotos: $GITHUB_REMOTE (GitHub) ↔ $GITLAB_REMOTE (GitLab)"

git fetch "$GITHUB_REMOTE" "$BRANCH" --tags --force
git fetch "$GITLAB_REMOTE" "$BRANCH" --tags --force

for remote in "$GITHUB_REMOTE" "$GITLAB_REMOTE"; do
  ref="$remote/$BRANCH"
  if ! git rev-parse --verify -q "$ref" >/dev/null; then
    echo "Aviso: $ref no existe todavía; se omite la fusión."
    continue
  fi
  if git merge-base --is-ancestor "$ref" HEAD; then
    echo "$ref ya está incluido."
    continue
  fi
  echo "Fusionando $ref…"
  if [ "$DRY_RUN" -eq 1 ]; then
    echo "  (dry-run) git merge --no-edit -m 'chore: sync from $remote [skip ci]' $ref"
  else
    git merge --no-edit -m "chore: sync from $remote [skip ci]" "$ref"
  fi
done

if [ "$DRY_RUN" -eq 1 ]; then
  echo "(dry-run) git push $GITHUB_REMOTE HEAD:$BRANCH"
  echo "(dry-run) git push $GITLAB_REMOTE HEAD:$BRANCH"
  exit 0
fi

git push "$GITHUB_REMOTE" "HEAD:$BRANCH"
git push "$GITLAB_REMOTE" "HEAD:$BRANCH"
git push "$GITHUB_REMOTE" --tags || true
git push "$GITLAB_REMOTE" --tags || true

echo "Sincronización completada: $(git rev-parse --short HEAD)"
