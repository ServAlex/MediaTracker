import uuid
from typing import Optional
from sqlalchemy.orm import Session
from sqlalchemy import or_, func

from . import models, schemas


def get_series(db: Session, series_id: uuid.UUID) -> Optional[models.SeriesItem]:
    return db.query(models.SeriesItem).filter(models.SeriesItem.id == series_id).first()


def list_series( db: Session, query_string: Optional[str] = None, status: Optional[str] = None):
    query = db.query(models.SeriesItem)

    # ILIKE = case-insensitive LIKE, Postgres-specific (plain SQL LIKE is
    # case-sensitive). %...% gives a "contains" match on the name.

    # .any(...) on an ARRAY column translates to Postgres's ANY(),
    # i.e. "does this array contain this value".
    #query = query.filter(models.SeriesItem.hashtags.any(tag))

    #query = query.filter(models.SeriesItem.name.ilike(f"%{queryString}%") or models.SeriesItem.hashtags.any.ilike(f"%{queryString}%"))

    if query_string:
        q = f"%{query_string}%"
        #query = query.filter(models.SeriesItem.name.ilike(q))
        query = query.filter(
            or_(
                models.SeriesItem.name.ilike(q),
                func.array_to_string(models.SeriesItem.hashtags, ",").ilike(q)
            )
        )
    if status:
        query = query.filter(models.SeriesItem.status == status)

    print(query.statement.compile(compile_kwargs={"literal_binds": True}))

    return query.order_by(models.SeriesItem.name).all()


def create_series(db: Session, payload: schemas.SeriesCreate) -> models.SeriesItem:
    item = models.SeriesItem(**payload.model_dump())
    db.add(item)
    db.commit()
    db.refresh(item)
    return item


def update_series(
    db: Session, series_id: uuid.UUID, payload: schemas.SeriesUpdate
) -> Optional[models.SeriesItem]:
    item = get_series(db, series_id)
    if not item:
        return None

    # exclude_unset=True -> only fields the client actually sent get applied,
    # so a PUT with just {"status": "done"} doesn't null out everything else.
    updates = payload.model_dump(exclude_unset=True)
    for field, value in updates.items():
        setattr(item, field, value)

    db.commit()
    db.refresh(item)
    return item


def delete_series(db: Session, series_id: uuid.UUID) -> bool:
    item = get_series(db, series_id)
    if not item:
        return False
    db.delete(item)
    db.commit()
    return True
