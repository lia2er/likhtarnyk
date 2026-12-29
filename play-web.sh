#!/bin/sh
# Відкриває веб-версію гри у браузері. Зупинити: Ctrl+C.
dir=$(cd "$(dirname "$0")" && pwd -P)
port=${1:-8123}
[ -f "$dir/Build/Web/index.html" ] || { echo "Немає Build/Web. Збери гру: меню «Ліхтарник → Зібрати для браузера»."; exit 1; }
echo "Гра: http://localhost:$port  (Ctrl+C — зупинити)"
(sleep 1; xdg-open "http://localhost:$port" >/dev/null 2>&1) &
exec python3 -m http.server "$port" --bind 127.0.0.1 --directory "$dir/Build/Web"
