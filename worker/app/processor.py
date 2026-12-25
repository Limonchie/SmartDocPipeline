import asyncio
import json
import logging
from uuid import UUID

import asyncpg
from .database import mark_completed

logger = logging.getLogger(__name__)


async def process_document(pool: asyncpg.Pool, body: bytes, delay_seconds: float) -> None:
    payload = json.loads(body.decode("utf-8"))
    if not isinstance(payload, dict):
        raise ValueError("Message payload must be a JSON object")

    document_id = str(UUID(str(payload["DocumentId"])))
    file_name = payload["FileName"]
    if not isinstance(file_name, str) or not file_name:
        raise ValueError("FileName must be a non-empty string")

    logger.info("Processing document %s (%s)", document_id, file_name)
    await asyncio.sleep(delay_seconds)
    await mark_completed(pool, document_id)
    logger.info("Document %s completed", document_id)
