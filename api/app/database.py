import os
from sqlalchemy import create_engine
from sqlalchemy.orm import sessionmaker, declarative_base

DATABASE_URL = os.getenv(
    "DATABASE_URL",
    "postgresql+psycopg2://series_user:series_pass@localhost:5432/series_db",
)

engine = create_engine(DATABASE_URL, echo=True)
SessionLocal = sessionmaker(autocommit=False, autoflush=False, bind=engine)
Base = declarative_base()


def get_db():
    """FastAPI dependency - roughly like injecting a scoped DbContext in ASP.NET Core.
    Opens one session per request via `yield`, always closes it after (the `finally`
    runs even if the request raises)."""
    db = SessionLocal()
    try:
        yield db
    finally:
        db.close()
