#!/usr/bin/env bash
# macOS Finder double-click launcher (counterpart to dev.cmd on Windows).

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
exec "$SCRIPT_DIR/dev.sh" "$@"
