# Architecture notes

## Message contract

```json
{
  "DocumentId": "00000000-0000-0000-0000-000000000000",
  "FileName": "generated-guid.txt"
}
```

The C# record serializer emits PascalCase property names by default. The Python Worker reads the same keys.

## Delivery semantics

The API publishes persistent messages to a durable queue. The Worker uses manual acknowledgements:
- ACK only after the PostgreSQL status update succeeds.
- Reject with `requeue=false` after a processing error; RabbitMQ routes the message to `doc_processing_dead_letters`.

This is at-least-once delivery, not exactly-once processing. The status update is idempotent for this MVP. Production should add bounded retry routing, DLQ replay tooling, idempotency keys for side effects, and a transactional outbox.

## Storage boundary

The current API deliberately does not persist file bytes. It validates the request and registers a processing job. MinIO is provisioned by Compose for the next iteration.
