#!/usr/bin/env bash

set -u

errors=0

check_command() {
    local command_name="$1"
    if command -v "$command_name" >/dev/null 2>&1; then
        printf 'OK: %s ist verfügbar.\n' "$command_name"
        return 0
    fi

    printf 'FEHLT: %s ist nicht verfügbar.\n' "$command_name"
    errors=$((errors + 1))
    return 1
}

check_dotnet() {
    local version
    version="$(dotnet --version 2>/dev/null)" || {
        printf 'FEHLT: Das .NET SDK ist nicht verfügbar.\n'
        errors=$((errors + 1))
        return
    }

    case "$version" in
        10.*)
            printf 'OK: .NET SDK %s ist verfügbar.\n' "$version"
            ;;
        *)
            printf 'UNGEEIGNET: .NET SDK %s gefunden; .NET 10 wird benötigt.\n' "$version"
            errors=$((errors + 1))
            ;;
    esac
}

check_gh_auth() {
    if gh auth status >/dev/null 2>&1; then
        printf 'OK: GitHub CLI ist authentifiziert.\n'
        return
    fi

    printf 'AKTION: GitHub CLI mit "gh auth login" authentifizieren.\n'
    errors=$((errors + 1))
}

check_command git
check_dotnet

if check_command gh; then
    check_gh_auth
else
    printf '\nGitHub CLI installieren:\n'
    printf '  macOS:  brew install gh\n'
    printf '  Debian: sudo apt install gh\n'
    printf '  Danach: gh auth login && gh auth setup-git\n'
fi

if ((errors > 0)); then
    printf '\nDie Entwicklungsumgebung ist noch nicht vollständig vorbereitet.\n'
    exit 1
fi

printf '\nDie Entwicklungsumgebung ist vorbereitet.\n'
