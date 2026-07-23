# Series Tracker API

## Run it

```
docker compose up --build
```

- API: http://localhost:8000
- Interactive docs (Swagger UI, generated automatically from your Pydantic
  schemas - worth mentioning in the interview): http://localhost:8000/docs
- Postgres is exposed on localhost:5432 if you want to connect with a client
  (user: series_user / pass: series_pass / db: series_db)

Tables are created automatically on API startup (`Base.metadata.create_all`),
so there's no separate migration step needed for this project.

## Try it

Create an item:
```
curl -X POST http://localhost:8000/series \
  -H "Content-Type: application/json" \
  -d '{"name": "Severance", "source_name": "Apple TV+", "hashtags": ["scifi", "thriller"], "link": "https://tv.apple.com/severance", "status": "watching"}'
```

List everything:
```
curl http://localhost:8000/series
```

Filter by name:
```
curl "http://localhost:8000/series?name=sever"
```

Filter by tag:
```
curl "http://localhost:8000/series?tag=scifi"
```

Update (partial - only send what changed):
```
curl -X PUT http://localhost:8000/series/<id> \
  -H "Content-Type: application/json" \
  -d '{"status": "done"}'
```

Delete:
```
curl -X DELETE http://localhost:8000/series/<id>
```

## Talking points for the interview

- **Layering**: `routers/` (HTTP concerns) -> `crud.py` (data access) ->
  `models.py` (SQLAlchemy entities) / `schemas.py` (Pydantic DTOs). Same
  separation you'd get from Controllers -> Services/Repositories -> Entities/DTOs
  in ASP.NET Core.
- **Dependency injection**: `Depends(get_db)` gives each request its own DB
  session and guarantees cleanup - conceptually the same as a scoped service
  in .NET's DI container.
- **Validation**: Pydantic validates and serializes automatically from type
  hints - no manual `ModelState.IsValid` checks.
- **Array filtering**: `hashtags.any(tag)` is a Postgres-specific "array
  contains" query. For a production version, a GIN index
  (`Index("ix_hashtags_gin", SeriesItem.hashtags, postgresql_using="gin")`)
  would keep tag filtering fast at scale; a normalized many-to-many
  `series_tags` table would be the fully-normalized alternative.
- **Migrations**: this project uses `create_all` for speed; a real project
  would use Alembic so schema changes are versioned, like EF Core migrations.
