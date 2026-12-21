#!/usr/bin/env bash

set -euo pipefail

if ! command -v gh >/dev/null 2>&1; then
    printf 'GitHub CLI fehlt. Zuerst "scripts/setup-dev.sh" ausführen.\n' >&2
    exit 1
fi

if ! gh auth status >/dev/null 2>&1; then
    printf 'GitHub CLI ist nicht authentifiziert. "gh auth login" ausführen.\n' >&2
    exit 1
fi

branch="$(git branch --show-current)"
if [[ -z "$branch" ]]; then
    printf 'Kein aktueller Branch gefunden. PRs können nicht aus einem detached HEAD erstellt werden.\n' >&2
    exit 1
fi

if [[ "$branch" == "develop" || "$branch" == "main" ]]; then
    printf 'Pull Requests dürfen nicht direkt aus %s erstellt werden.\n' "$branch" >&2
    exit 1
fi

if [[ -n "$(git status --porcelain)" ]]; then
    printf 'Der Arbeitsbaum enthält nicht committete Änderungen.\n' >&2
    exit 1
fi

git push --set-upstream origin "$branch"
gh pr create --base develop --head "$branch" --fill
