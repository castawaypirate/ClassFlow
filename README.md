# ClassFlow

I teach a friend programming, and ClassFlow is where I log each lesson: when it happened, what we covered, how long it took, my notes, and whether it has been paid. It runs on a Raspberry Pi at home.

## Features

- **Lessons grouped by season and month**, newest first. A lesson is added with a one-line title, and the date written in the title (day-month-year) decides where it goes; a title without a date uses the day it was added.
- **A detail view for each lesson** with subjects, minutes (shown as a progress circle against a configurable maximum), a paid flag, and arrows to move to the previous or next lesson.
- **Markdown notes with attachments.** Images and files can be added to the notes. The rendered HTML is sanitized before it is shown, and uploads are limited to an allowlist of file types and 25 MB. They are served with a sandboxing Content Security Policy, and anything that isn't an image is served as a download. Deleting a lesson also deletes its files, unless another lesson links to them.
- **A lesson timer** that survives page reloads, because its start time is stored in the database. Its minutes are credited to the lesson once, even when the timer is open in two tabs.
- **An activity heatmap** per year: a week-by-week grid, streaks, totals, a monthly chart of lesson count against average length, and a seasonality chart.

## Tech stack

- **Blazor** with interactive server rendering on **.NET 10**
- **Entity Framework Core 10** with **SQLite**; migrations are applied at startup
- [PSC.Blazor.Components.MarkdownEditor](https://github.com/erossini/BlazorMarkdownEditor) for notes, [HtmlSanitizer](https://github.com/mganss/HtmlSanitizer) for the rendered HTML
- **Serilog**, logging to the console and to daily error log files
- **xUnit**: 74 tests for date parsing, heatmap statistics, the timer, timer credit, notes sanitizing, upload rules and storage, and progress colours
- **Docker**: a multi-stage build that cross-compiles for arm64, runs as a non-root user and has a health check endpoint

## Project layout

```
Components/        Blazor pages (Home, Timer, Heatmap), the lesson modal and the layout
Infrastructure/    the EF Core DbContext and migrations
Models/            the Entry (lesson) model
Services/          the lesson timer and the upload rules and storage
Utilities/         date parsing, heatmap statistics, seasons, notes sanitizing, timer credit
tests/             the xUnit test project
```

## Running locally

Needs the .NET 10 SDK.

```
dotnet run    # serves http://localhost:5188; the SQLite database is created in Database/
dotnet test   # runs the test suite
```

## Deployment

On the Pi, `docker-compose.yml` runs the published `castawaypirate/classflow:latest` image, built for arm64. The port is bound to `127.0.0.1`, and a reverse proxy with authentication sits in front of it. **ClassFlow has no login of its own, so don't expose it directly.**

The compose file runs the published image and doesn't build this checkout, so don't use `docker compose up --build` here.

```
# build and push the image (from any machine)
docker buildx build --platform linux/arm64 -t castawaypirate/classflow:latest --push .

# then on the Pi
docker compose pull
docker compose up -d
```

The database, logs and uploads live in `classflow-data/` next to the compose file.

## How it was built

I designed the features and I review, test and deploy every change. Most of the code was written with AI coding agents.

## License

MIT, see [LICENSE](LICENSE).
