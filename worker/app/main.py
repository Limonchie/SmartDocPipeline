import asyncio
import logging
import signal

from .config import Settings
from .consumer import run_consumer
from .database import create_pool

logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s %(levelname)s %(name)s %(message)s",
)
logger = logging.getLogger("smartdoc.worker")


async def main() -> None:
    settings = Settings.from_env()
    pool = await create_pool(settings.database_url)
    stop_event = asyncio.Event()
    loop = asyncio.get_running_loop()

    for sig in (signal.SIGINT, signal.SIGTERM):
        try:
            loop.add_signal_handler(sig, stop_event.set)
        except NotImplementedError:
            pass

    try:
        await run_consumer(settings, pool, stop_event)
    finally:
        await pool.close()
        logger.info("Worker resources closed")


if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        logger.info("Worker interrupted")
