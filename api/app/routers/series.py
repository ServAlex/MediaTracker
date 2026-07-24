import uuid
from typing import List, Optional
from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session

from .. import schemas, crud
from ..database import get_db

router = APIRouter(prefix="/series", tags=["series"])


@router.get("", response_model=List[schemas.SeriesRead])
def list_series(
    query_string: Optional[str] = None,
    status: Optional[str] = None,
    db: Session = Depends(get_db),
):
    """Filter by name (partial, case-insensitive) and/or tag (exact match)."""
    return crud.list_series(db, query_string=query_string, status=status)


@router.post("", response_model=schemas.SeriesRead, status_code=201)
def create_series(payload: schemas.SeriesCreate, db: Session = Depends(get_db)):
    return crud.create_series(db, payload)


@router.get("/{series_id}", response_model=schemas.SeriesRead)
def get_series(series_id: uuid.UUID, db: Session = Depends(get_db)):
    item = crud.get_series(db, series_id)
    if not item:
        raise HTTPException(status_code=404, detail="Series not found")
    return item


@router.put("/{series_id}", response_model=schemas.SeriesRead)
def update_series(
    series_id: uuid.UUID, payload: schemas.SeriesUpdate, db: Session = Depends(get_db)
):
    item = crud.update_series(db, series_id, payload)
    if not item:
        raise HTTPException(status_code=404, detail="Series not found")
    return item


@router.delete("/{series_id}", status_code=204)
def delete_series(series_id: uuid.UUID, db: Session = Depends(get_db)):
    deleted = crud.delete_series(db, series_id)
    if not deleted:
        raise HTTPException(status_code=404, detail="Series not found")
