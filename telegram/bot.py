#!/usr/bin/env python3
"""Бот «Ліхтарника» в Telegram. Потрібен лише Python, без додаткових бібліотек.

  python3 telegram/bot.py setup   кнопка «Грати», опис і команди (досить один раз)
  python3 telegram/bot.py run     відповідати на /start, доки програма працює (необов'язково)

Токен дає @BotFather. Скрипт бере його зі змінної TELEGRAM_BOT_TOKEN або питає.
Токен — це пароль від бота: не зберігай його у файлах проєкту й нікому не показуй.
"""
import getpass
import json
import os
import sys
import time
import urllib.error
import urllib.request

URL = os.environ.get("GAME_URL", "https://lia2er.github.io/likhtarnyk/")

# Кнопка, короткий опис (до 120), опис (до 512), відповідь на /start, пояснення команди.
TEXTS = {
    "uk": ("Грати", "Рогалик-виживання за мотивами українського фольклору. Поверни сонце, що запалося під землю.",
           "Того Великодня Вій глянув на сонце, і воно запалося під землю. Лишилося чотири жарини. Ти ліхтарник, і шукати їх тобі.\n\n"
           "Запалюй ліхтарі, відганяй нетель і доживи до ранку.\n\nГру створено за допомогою штучного інтелекту.",
           "Ніч довга. Не дай вогню згаснути.\n\nНайзручніше грати, повернувши телефон горизонтально.", "Почати гру"),
    "en": ("Play", "A survivor roguelite inspired by Ukrainian folklore. Bring back the sun that sank into the earth.",
           "One Easter morning Viy looked at the sun, and it sank into the earth. Four embers are left. You are the lamplighter, and they are yours to find.\n\n"
           "Light the lanterns, chase off the moths and live to see the morning.\n\nThis game was created with the help of artificial intelligence.",
           "The night is long. Don't let the fire die.\n\nTurn your phone sideways for the best view.", "Start the game"),
}


def call(token, method, **data):
    request = urllib.request.Request(f"https://api.telegram.org/bot{token}/{method}", json.dumps(data).encode(), {"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=70) as response:
            return json.load(response)["result"]
    except urllib.error.HTTPError as error:
        # Адресу не показуємо: у ній токен.
        reason = json.load(error).get("description", error.code)
        raise RuntimeError(f"{method}: {reason}") from None


def setup(token):
    me = call(token, "getMe")
    call(token, "setChatMenuButton", menu_button={"type": "web_app", "text": TEXTS["en"][0], "web_app": {"url": URL}})
    for language, (_, short, long, _, command) in TEXTS.items():
        # Англійська — ще й типова для всіх інших мов.
        for code in ([language, ""] if language == "en" else [language]):
            call(token, "setMyShortDescription", short_description=short, language_code=code)
            call(token, "setMyDescription", description=long, language_code=code)
            call(token, "setMyCommands", commands=[{"command": "start", "description": command}], language_code=code)
    print(f"Готово: https://t.me/{me['username']} — кнопка «{TEXTS['en'][0]}» відкриває {URL}")


def run(token):
    print("Бот відповідає на /start. Зупинити: Ctrl+C")
    offset = 0
    while True:
        try:
            for update in call(token, "getUpdates", offset=offset, timeout=50, allowed_updates=["message"]):
                offset = update["update_id"] + 1
                message = update.get("message") or {}
                if message.get("chat", {}).get("type") != "private":
                    continue
                texts = TEXTS["uk" if message.get("from", {}).get("language_code", "").startswith("uk") else "en"]
                call(token, "sendMessage", chat_id=message["chat"]["id"], text=texts[3],
                     reply_markup={"inline_keyboard": [[{"text": texts[0], "web_app": {"url": URL}}]]})
        except (RuntimeError, OSError) as error:
            print("Помилка, спробую ще раз:", str(error).replace(token, "***"), file=sys.stderr)
            time.sleep(5)


if __name__ == "__main__":
    action = {"setup": setup, "run": run}.get(sys.argv[1] if len(sys.argv) == 2 else "")
    if not action:
        sys.exit(__doc__)
    try:
        action((os.environ.get("TELEGRAM_BOT_TOKEN") or getpass.getpass("Токен бота: ")).strip())
    except KeyboardInterrupt:
        pass
    except (RuntimeError, OSError) as error:
        sys.exit(f"Не вийшло: {error}")
