import enum
import uuid
from sqlalchemy import Column, String, Enum as SqlEnum
from sqlalchemy.dialects.postgresql import ARRAY, UUID
from .database import Base


class Status(str, enum.Enum):
    watching = "watching"
    done = "done"
    to_watch = "to_watch"


class SeriesItem(Base):
    __tablename__ = "series_items"

    id = Column(UUID(as_uuid=True), primary_key=True, default=uuid.uuid4)
    name = Column(String, nullable=False, index=True)
    source_name = Column(String, nullable=True)

    # Native Postgres array - simplest option for a small tag list.
    # If tags needed their own metadata (color, owner, etc.) a proper
    # many-to-many table would be the "right" normalized answer instead.
    hashtags = Column(ARRAY(String), nullable=False, server_default="{}")

    link = Column(String, nullable=True)
    status = Column(
        SqlEnum(Status, name="series_status"),
        nullable=False,
        default=Status.to_watch,
    )
