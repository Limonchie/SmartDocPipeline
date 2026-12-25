from dataclasses import dataclass
import os


@dataclass(frozen=True)
class Settings:
    database_url: str
    rabbitmq_host: str
    rabbitmq_port: int
    rabbitmq_user: str
    rabbitmq_password: str
    rabbitmq_vhost: str
    queue_name: str
    prefetch_count: int
    processing_delay_seconds: float

    @classmethod
    def from_env(cls) -> "Settings":
        required = ("DATABASE_URL", "RABBITMQ_PASSWORD")
        missing = [key for key in required if not os.getenv(key)]
        if missing:
            raise RuntimeError(f"Missing required environment variables: {', '.join(missing)}")

        return cls(
            database_url=os.environ["DATABASE_URL"],
            rabbitmq_host=os.getenv("RABBITMQ_HOST", "localhost"),
            rabbitmq_port=int(os.getenv("RABBITMQ_PORT", "5672")),
            rabbitmq_user=os.getenv("RABBITMQ_USER", "smartdoc"),
            rabbitmq_password=os.environ["RABBITMQ_PASSWORD"],
            rabbitmq_vhost=os.getenv("RABBITMQ_VHOST", "/"),
            queue_name=os.getenv("QUEUE_NAME", "doc_processing_queue"),
            prefetch_count=max(1, int(os.getenv("PREFETCH_COUNT", "5"))),
            processing_delay_seconds=max(0.0, float(os.getenv("PROCESSING_DELAY_SECONDS", "3"))),
        )
