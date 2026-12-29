#!/bin/sh
# Збирає гру для браузера в Build/Web. Потрібен модуль Web Build Support:
# типово береться клон редактора з ../.tools/editor, де він уже є.
dir=$(cd "$(dirname "$0")" && pwd -P)
UNITY_EDITOR=${UNITY_EDITOR:-$(cd "$dir/../.tools/editor/Editor" && pwd -P)/Unity}
export UNITY_EDITOR
mkdir -p "$dir/Logs"
echo "Збираю, це кілька хвилин. Журнал: $dir/Logs/web.log"
"$dir/unity.sh" -batchmode -quit -buildTarget WebGL -logFile - -executeMethod Likhtarnyk.EditorTools.ProjectBuilder.BuildWeb > "$dir/Logs/web.log" 2>&1 \
  && echo "Готово: $dir/Build/Web" || { echo "Не вийшло, дивись журнал"; exit 1; }
