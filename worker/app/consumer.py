import asyncio
import logging

import aio_pika
from aio_pika import ExchangeType

from .config import Settings
from .processor import process_document

logger = logging.getLogger(__name__)
DLX_NAME = "doc_processing_dlx"
DLQ_NAME = "doc_processing_dead_letters"


async def run_consumer(settings: Settings, pool, stop_event: asyncio.Event) -> None:
    connection = await aio_pika.connect_robust(
        host=settings.rabbitmq_host,
        port=settings.rabbitmq_port,
        login=settings.rabbitmq_user,
        password=settings.rabbitmq_password,
        virtualhost=settings.rabbitmq_vhost,
        heartbeat=60,
        client_properties={"connection_name": "smartdoc-worker"},
    )

    try:
        channel = await connection.channel()
        await channel.set_qos(prefetch_count=settings.prefetch_count)

        dead_exchange = await channel.declare_exchange(DLX_NAME, ExchangeType.DIRECT, durable=True)
        dead_queue = await channel.declare_queue(DLQ_NAME, durable=True)
        await dead_queue.bind(dead_exchange, routing_key="dead")

        main_queue = await channel.declare_queue(
            settings.queue_name,
            durable=True,
            arguments={
                "x-dead-letter-exchange": DLX_NAME,
                "x-dead-letter-routing-key": "dead",
            },
        )

        async def handle_message(message: aio_pika.IncomingMessage) -> None:
            try:
                await process_document(pool, message.body, settings.processing_delay_seconds)
            except asyncio.CancelledError:
                raise
            except Exception:
                logger.exception("Message processing failed; rejecting to DLQ (message_id=%s)", message.message_id)
                try:
                    await message.reject(requeue=False)
                except Exception:
                    logger.exception("Reject failed; broker may redeliver the message")
            else:
                await message.ack()
                logger.info("Message ACKed (message_id=%s)", message.message_id)

        consumer_tag = await main_queue.consume(handle_message, no_ack=False)
        logger.info("Consuming queue %s; DLQ is %s", settings.queue_name, DLQ_NAME)

        await stop_event.wait()
        await main_queue.cancel(consumer_tag)
        logger.info("RabbitMQ consumer stopped")
    finally:
        await connection.close()
