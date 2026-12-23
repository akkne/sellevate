"""Start one private llama.cpp process for the terminal demo, then stop only that child."""
import contextlib
import http.client
import json
import os
from pathlib import Path
import shutil
import signal
import socket
import subprocess
import sys
import time

PROJECT = Path(__file__).resolve().parent
HOST = "127.0.0.1"
PORT = 49387
USAGE = """Локальный тренажёр Sellevate

python3 scripts/buyer-demo/local.py --list [поиск]
python3 scripts/buyer-demo/local.py ПУТЬ_К_МОДЕЛИ.gguf [сценарий] [уровень]

По умолчанию выбраны crm-archive и standard.
Уровни — novice, standard, advanced, expert, professional.
Нужны .NET 9 и llama-server в PATH или путь к нему в LLAMA_SERVER.
Файл модели подготовьте заранее. Тренажёр не загружает веса и не использует облачные модели."""


def free_port():
    with socket.socket() as check:
        if os.name == "posix":
            check.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        try:
            check.bind((HOST, PORT))
            check.listen(1)
            return True
        except OSError:
            return False


@contextlib.contextmanager
def owned_process(command, **options):
    child = subprocess.Popen(command, **options)
    try:
        yield child
    finally:
        if child.poll() is None:
            child.terminate()
            try:
                child.wait(timeout=8)
            except subprocess.TimeoutExpired:
                child.kill()
                child.wait()


def ready(server):
    deadline = time.monotonic() + 120
    while server.poll() is None and time.monotonic() < deadline:
        connection = http.client.HTTPConnection(HOST, PORT, timeout=1)
        try:
            connection.request("GET", "/health")
            response = connection.getresponse()
            if response.status == 200:
                status = json.loads(response.read(4096))
                if isinstance(status, dict) and status.get("status") == "ok":
                    return server.poll() is None
        except (OSError, http.client.HTTPException, ValueError):
            pass
        finally:
            connection.close()
        time.sleep(0.25)
    return False


def main(args):
    if not args or args[0] in ("--help", "-h"):
        print(USAGE)
        return 0
    dotnet = shutil.which("dotnet")
    if not dotnet:
        print("Добавьте .NET 9 в PATH.", file=sys.stderr)
        return 2
    build = [dotnet, "build", str(PROJECT), "--configuration", "Release", "--nologo", "--verbosity", "quiet"]
    run = [dotnet, str(PROJECT / "bin/Release/net9.0/Sellevate.BuyerDemo.dll")]
    if args[0] == "--list":
        if subprocess.run(build).returncode:
            return 1
        with owned_process([*run, *args]) as listing:
            return listing.wait()
    binary = shutil.which(os.environ.get("LLAMA_SERVER", "llama-server"))
    model = Path(args[0]).expanduser().resolve()
    if not binary or not model.is_file() or model.suffix.lower() != ".gguf" or len(args) > 3:
        print("Проверьте путь к llama-server, файл GGUF и параметры запуска.\n" + USAGE, file=sys.stderr)
        return 2
    if not free_port():
        print(f"Порт {HOST}:{PORT} недоступен. Уже запущенные процессы оставлены без изменений.", file=sys.stderr)
        return 1
    command = [binary, "-m", str(model), "--host", HOST, "--port", str(PORT), "--alias", "buyer-probe",
               "--no-webui", "--parallel", "1", "-t", "3", "-c", "4096", "--reasoning", "off",
               "--chat-template-kwargs", '{"enable_thinking":false}', "--no-warmup"]
    if subprocess.run(build).returncode:
        return 1
    print("Запускаю локальную модель…", flush=True)
    with owned_process(command, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL) as server:
        if not ready(server):
            print("Локальная модель не запустилась. Проверьте версию llama.cpp и доступную память.", file=sys.stderr)
            return 1
        with owned_process([*run, *args[1:]]) as demo:
            return demo.wait()


def terminate(number, _frame):
    raise SystemExit(128 + number)


if __name__ == "__main__":
    signal.signal(signal.SIGTERM, terminate)
    if hasattr(signal, "SIGHUP"):
        signal.signal(signal.SIGHUP, terminate)
    try:
        sys.exit(main(sys.argv[1:]))
    except KeyboardInterrupt:
        sys.exit(130)
    except OSError as error:
        print(f"Не удалось запустить локальную тренировку. {error}", file=sys.stderr)
        sys.exit(1)
