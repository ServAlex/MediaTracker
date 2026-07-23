import uuid
from typing import List, Optional
from pydantic import BaseModel, ConfigDict
from .models import Status


class SeriesBase(BaseModel):
    name: str
    source_name: Optional[str] = None
    hashtags: List[str] = []
    link: Optional[str] = None
    status: Status = Status.to_watch


class SeriesCreate(SeriesBase):
    pass


class SeriesUpdate(BaseModel):
    """All fields optional - lets the frontend send only what changed."""
    name: Optional[str] = None
    source_name: Optional[str] = None
    hashtags: Optional[List[str]] = None
    link: Optional[str] = None
    status: Optional[Status] = None


class SeriesRead(SeriesBase):
    id: uuid.UUID

    # Lets Pydantic build this straight from a SQLAlchemy object's attributes,
    # similar to what AutoMapper does when mapping entity -> DTO.
    model_config = ConfigDict(from_attributes=True)
