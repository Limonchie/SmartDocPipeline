# SmartDocPipeline

MVP асинхронного конвейера обработки документов.

## Архитектура

```text
Client -> .NET 8 Minimal API -> PostgreSQL (Processing)
                    |
                    +----> RabbitMQ: doc_processing_queue
                                      |
                                      v
                              Python 3.11 Worker
                                      |
                                      +---- asyncpg UPDATE
                                      v
                                  PostgreSQL (Completed)
```

**Стек:** C# .NET 8 Minimal API, EF Core/Npgsql, Python 3.11, aio-pika, asyncpg, PostgreSQL 15, RabbitMQ, MinIO, Docker Compose.

## Быстрый запуск

Требуется Docker Engine/Desktop и Docker Compose v2.

1. Создайте `.env` из примера:

Linux/macOS:
```bash
cp .env.example .env
```

PowerShell:
```powershell
Copy-Item .env.example .env
```

2. Задайте в `.env` собственные длинные пароли. Не добавляйте `.env` в Git.
3. Проверьте конфигурацию и запустите:

```bash
docker compose config
docker compose build
docker compose up -d
docker compose ps
```

4. Посмотрите логи:

```bash
docker compose logs -f api worker
```

5. Проверьте API:

```bash
curl http://localhost:5000/health
```

6. Отправьте TXT:

```bash
printf "SmartDocPipeline smoke test\n" > sample.txt
curl -i -X POST http://localhost:5000/api/documents \
  -F "file=@sample.txt;type=text/plain"
```

Ответ `202 Accepted` содержит `documentId`. Через несколько секунд запросите:

```bash
curl http://localhost:5000/api/documents/<DOCUMENT_ID>
```

Ожидаемый статус — `Completed`.

## Адреса

- API: http://localhost:5000
- Health: http://localhost:5000/health
- RabbitMQ Management: http://localhost:15672
- MinIO Console: http://localhost:9001

Учетные данные сервисов находятся в `.env`.

## API

### POST /api/documents

Принимает `multipart/form-data`, поле `file`.

- Допустимые расширения: `.pdf`, `.txt`.
- Максимальный размер: 10 MiB.
- Сохраняет метаданные со статусом `Processing`.
- Публикует JSON с `DocumentId` и `FileName` в `doc_processing_queue`.
- Возвращает `202 Accepted`.

### GET /api/documents/{id}

Возвращает идентификатор, имя, статус и дату создания.

## Полезные команды

```bash
docker compose ps
docker compose logs -f api
docker compose logs -f worker
docker compose restart worker
docker compose down
```

Удаление всех контейнеров и данных:
```bash
docker compose down -v
```
`down -v` удаляет volumes PostgreSQL, RabbitMQ и MinIO. Не используйте его, если данные нужно сохранить.

## Границы текущего MVP

1. API **не сохраняет бинарное содержимое файла**. Сейчас выполняются валидация запроса и регистрация метаданных. MinIO поднят, но интеграция загрузки в него ещё не реализована.
2. Worker имитирует обработку через `asyncio.sleep(3)`. OCR/AI-процессинга пока нет.
3. `EnsureCreated` создаёт схему для новой базы, но не заменяет EF Core migrations при обновлении схемы.
4. Запись в PostgreSQL и публикация в RabbitMQ — две отдельные операции. Для устранения окна потери события при аварии между ними нужен Transactional Outbox.
5. Ошибочные сообщения направляются в DLQ `doc_processing_dead_letters`. В этом MVP нет автоматического retry/replay. Для production добавьте ограниченные retry-попытки, алерты и управляемый replay из DLQ.
6. Проверяется расширение, а не реальное содержимое файла. Для production добавьте MIME/signature validation, антивирусную проверку, аутентификацию, авторизацию, TLS, rate limiting и аудит.
7. Секреты передаются через `.env`; не используйте демонстрационные пароли в production. Если пароль содержит URL-reserved символы, его нужно URL-encode в `DATABASE_URL`.

## Локальная разработка без Docker

API:
```bash
cd src/SmartDoc.Api
dotnet restore
dotnet run
```

Worker:
```bash
cd worker
python -m venv .venv
# Linux/macOS:
source .venv/bin/activate
# Windows PowerShell:
# .venv\Scripts\Activate.ps1
pip install -r requirements.txt
python -m app.main
```

Для локального запуска задайте переменные `ConnectionStrings__Postgres`, `RabbitMq__*`, `DATABASE_URL` и `RABBITMQ_*`.