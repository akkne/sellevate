# Qwen3-4B-GGUF в локальном llama.cpp

Статус на 23 декабря 2026 года — **отключена**. Локальная генерация через `llama.cpp` и консольный тренажёр удалены по решению владельца. Тренировки на сайте используют провайдеры установки. В текущих тестах [транспорт](../../tests/backend/Ai.Tests/Research/BuyerProbe.cs) возвращает сохранённые ответы в памяти без подключения к модели.

В исследовании использовали `Qwen/Qwen3-4B-GGUF`, квантование `Q4_K_M`, лицензия Apache 2.0. Модель играла обе стороны вымышленных диалогов и участвовала в разборе. Это позволяло сравнивать версии без расходования квот внешних провайдеров. [Исходники опыта и инструкции](https://github.com/akkne/sellevate/tree/47acbad75ec71c7627ed4c0d49ba4b532fe5c268/docs/research/buyer) сохранены в истории. Повтор старой генерации возможен в отдельной копии той ревизии со стендом указанной версии.

[Модель и условия](https://huggingface.co/Qwen/Qwen3-4B-GGUF) · [Сервер](https://github.com/ggml-org/llama.cpp/tree/master/tools/server) · [Сборка b13649](https://github.com/ggml-org/llama.cpp/releases/tag/b13649) · [Контракт эксперимента](../../tests/backend/Ai.Tests/Research/BuyerProbe.api.md).
