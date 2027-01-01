#!/bin/zsh
set -eu
root="${0:A:h:h}"
cd "$root"
port="${SELLEVATE_DEMO_PORT:-4178}"
if [[ "$port" != <1024-65535> ]]; then
    print -u2 "Укажите порт от 1024 до 65535 в SELLEVATE_DEMO_PORT."
    exit 1
fi
url="http://127.0.0.1:$port"
demo_is_ready() {
    /usr/bin/curl --noproxy '*' -sf -m 2 -D - -o /dev/null "$url/api/status" |
        /usr/bin/grep -iq '^X-Sellevate-Demo: astra'
}
show_demo() {
    print "Sellevate · Синтетические данные · $url/"
    if [[ "${SELLEVATE_DEMO_NO_OPEN:-}" != "1" ]]; then
        if [[ -d "/Applications/Google Chrome.app" ]]; then
            /usr/bin/open -a "Google Chrome" "$url/"
        else
            /usr/bin/open "$url/"
        fi
    fi
}

if demo_is_ready; then
    show_demo
    exit 0
fi
if /usr/bin/nc -z 127.0.0.1 "$port" >/dev/null 2>&1; then
    print -u2 "Порт $port занят другой программой. Её работа не прервана."
    exit 1
fi

path=("$HOME/.local/bin" "$root/.local-run/dotnet" $path /opt/homebrew/bin /usr/local/bin /usr/local/share/dotnet "$HOME/.dotnet" "$HOME"/.nvm/versions/node/*/bin(NOn))
if ! command -v node >/dev/null || ! command -v npm >/dev/null; then
    print -u2 "Для запуска нужны Node.js 22.12 или новее и npm."
    exit 1
fi
if ! command -v dotnet >/dev/null; then
    print -u2 "Для сервера стенда установите .NET SDK 9."
    exit 1
fi
if ! command -v codex >/dev/null || ! codex login status >/dev/null 2>&1; then
    print -u2 "Для диалога нужна авторизация Codex с доступом к Astra. Выполните codex login в терминале."
    exit 1
fi
mkdir -p .local-run
lock=".local-run/demo-start-$port"
if ! mkdir "$lock" 2>/dev/null; then
    for attempt in {1..120}; do
        if demo_is_ready; then show_demo; exit 0; fi
        if [[ -r "$lock/pid" ]] && ! kill -0 "$(<"$lock/pid")" 2>/dev/null; then break; fi
        /bin/sleep 0.25
    done
    if [[ -r "$lock/pid" ]] && kill -0 "$(<"$lock/pid")" 2>/dev/null; then
        print "Сборка уже запущена в другом окне. Дождитесь открытия браузера."
        exit 0
    fi
fi
print "$$" > "$lock/pid"
function release_demo_lock() {
    if [[ -r "$lock/pid" && "$(<"$lock/pid")" == "$$" ]]; then
        /bin/unlink "$lock/pid"
        /bin/rmdir "$lock"
    fi
}
trap release_demo_lock EXIT
(
    cd frontend
    if [[ ! -x node_modules/.bin/vite ]]; then npm ci --no-fund --no-audit; fi
    npm run demo:build
)
print 'Чтобы остановить показ, нажмите Ctrl+C в этом окне.'
(
    for attempt in {1..1200}; do
        if demo_is_ready; then show_demo; exit 0; fi
        /bin/sleep 0.25
    done
    print -u2 "Стенд не отвечает. Проверьте сообщения в этом окне."
) &
watcher=$!
trap 'kill "$watcher" 2>/dev/null || true; release_demo_lock' EXIT
node backend/demo-preview/server.mjs
