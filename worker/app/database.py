import asyncio
import logging
import asyncpg

logger = logging.getLogger(__name__)


async def create_pool(database_url: str) -> asyncpg.Pool:
    for attempt in range(1, 13):
        try:
            pool = await asyncpg.create_pool(
                dsn=database_url,
                min_size=1,
                max_size=10,
                command_timeout=30,
                timeout=10,
            )
            async with pool.acquire() as connection:
                await connection.execute("SELECT 1")
            logger.info("PostgreSQL connection pool initialized")
            return pool
        except (asyncpg.PostgresError, OSError, asyncio.TimeoutError):
            delay = min(2 ** (attempt - 1), 20)
            logger.exception("PostgreSQL connection attempt %s/12 failed", attempt)
            if attempt == 12:
                raise
            await asyncio.sleep(delay)
    raise RuntimeError("PostgreSQL connection attempts exhausted")


async def mark_completed(pool: asyncpg.Pool, document_id: str) -> None:
    async with pool.acquire() as connection:
        result = await connection.execute(
            "UPDATE documents SET status = $1 WHERE id = $2::uuid",
            "Completed",
            document_id,
        )
    if result == "UPDATE 0":
        raise LookupError(f"Document {document_id} does not exist")
