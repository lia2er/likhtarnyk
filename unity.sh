#!/bin/sh
# Запускає Unity Editor у середовищі Unity Hub (там лежить ліцензія).
# Кеш, тимчасові файли та HOME підмінено, щоб усе лишалося в теці проєкту.
#   ./unity.sh                          відкрити проєкт
#   ./unity.sh -batchmode -quit ...     будь-які аргументи редактора
dir=$(cd "$(dirname "$0")" && pwd -P)
editor=${UNITY_EDITOR:-$dir/../../Crucials/6000.7.1f1/Editor/Unity}
mkdir -p "$dir/.cache/tmp" "$dir/.cache/home" "$dir/Logs"
run='export UPM_CACHE_ROOT="$1/.cache/upm" XDG_CACHE_HOME="$1/.cache" TMPDIR="$1/.cache/tmp" HOME="$1/.cache/home"; e=$2; p=$1; shift 2; exec nice -n 10 "$e" -projectPath "$p" "$@"'
set -- flatpak run --command=sh com.unity.UnityHub -c "$run" sh "$dir" "$editor" "$@"
if [ -f /.flatpak-info ]; then exec flatpak-spawn --host "$@"; else exec "$@"; fi
