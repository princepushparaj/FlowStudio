# Flow Studio

Web app (projects, assets, imports, status) -> PostgreSQL <- Engine -> Chrome extension -> Google Flow

## Setup
1. PostgreSQL reachable by both machines. Set on each (then open a new terminal):
   setx ConnectionStrings__Flow "Host=<db-host>;Port=<db-port>;Database=flow;Username=<user>;Password=<password>;SSL Mode=Require"
   (Drop SSL Mode only for a local test database without TLS; this machine's local server is on port 5429.)
2. Web machine: dotnet run --project src/FlowStudio.Web  -> http://localhost:5080. EF Core migrations
   run on startup and create the database/schema if needed; the configured PostgreSQL role must be able
   to create the database and tables.
3. Engine machine: install Chrome and FFmpeg (ffmpeg and ffprobe on PATH). Load the extension folder
   (chrome://extensions > Load unpacked), open one Flow tab in its own window, fill in Selectors in
   src/FlowStudio.Engine/appsettings.json, then: dotnet run --project src/FlowStudio.Engine
   Turn off Chrome's "Ask where to save each file".

## Use
Create a project, save its style, upload assets, import a CSV (test with one row first).

## Limits
- No login: the web app listens on localhost only. Add authentication before exposing it.
- One engine only. Final videos stay on the engine machine.
- Overlays are static PNGs. Per-shot caption text and narration are not added.
- Automating Flow may breach Google's terms; the run stops on "unusual activity".
