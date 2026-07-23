from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware

from .database import Base, engine
from .routers import series

# Dev-only convenience: creates tables from the models if they don't exist yet.
# In a real project you'd use Alembic migrations instead (the Python equivalent
# of EF Core migrations) so schema changes are tracked and repeatable.
Base.metadata.create_all(bind=engine)

app = FastAPI(title="Series Tracker API")

app.add_middleware(
    CORSMiddleware,
    allow_origins=["http://localhost:5173"],  # Vite's default dev server port
    allow_methods=["*"],
    allow_headers=["*"],
)

app.include_router(series.router)


@app.get("/health")
def health():
    return {"status": "ok"}
