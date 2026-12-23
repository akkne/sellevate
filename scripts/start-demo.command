#!/bin/zsh
# Works in the repository and in the self-contained local presentation folder.
set -eu
root="${0:A:h}"
if [[ "${root:t}" == "scripts" ]]; then root="${root:h}"; fi
if [[ -f "$root/.sellevate/backend/demo-preview/server.mjs" ]]; then root="$root/.sellevate"; fi
cd "$root"
url="http://127.0.0.1:4178"
demo_is_ready() {
    /usr/bin/curl --noproxy '*' -sf -m 2 -D - -o /dev/null "$url/voice" |
        /usr/bin/grep -iq '^X-Sellevate-Demo: local'
}
show_demo() {
    print "Sellevate · Только синтетические данные · $url/"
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
if /usr/bin/nc -z 127.0.0.1 4178 >/dev/null 2>&1; then
    print -u2 "Порт 4178 занят другой программой. Её работа не прервана."
    exit 1
fi

path=("$root/.local-run/bin" $path /opt/homebrew/bin /usr/local/bin "$HOME"/.nvm/versions/node/*/bin(NOn))
if ! command -v node >/dev/null; then
    print -u2 "Для запуска из репозитория нужен Node.js 22.12 или новее."
    exit 1
fi
if [[ ! -s .local-run/demo/index.html ]]; then
    if [[ ! -d frontend ]]; then
        print -u2 "Папка демо неполная. Откройте исходный комплект целиком."
        exit 1
    fi
    (
        cd frontend
        if [[ ! -d node_modules ]]; then npm ci --no-fund --no-audit; fi
        npm run demo:build
    )
fi
print 'Чтобы остановить показ, нажмите Ctrl+C в этом окне.'
(
    for attempt in {1..100}; do
        if demo_is_ready; then show_demo; exit 0; fi
        /bin/sleep 0.1
    done
    print -u2 "Показ не запустился. Проверьте сообщения в этом окне."
) &
exec node backend/demo-preview/server.mjs
