# Deployment configuration

## Local container stack

Use the root `docker-compose.yml`. Set unique values for `POSTGRES_PASSWORD`, `ML_SERVICE_API_KEY` (32+ characters), `JWT_SECRET_KEY` (32+ bytes), `BOOTSTRAP_ADMIN_EMAIL`, and `BOOTSTRAP_ADMIN_PASSWORD` in the shell or an untracked `.env` file. The compose stack builds independent Next.js, ASP.NET Core, and Python images. Only Next.js is bound to host port 3000; it proxies API calls server-side. The API calls the ML service over the compose network and both require the same service key. PostgreSQL is durable through its named volume; the ML model volume is a local cache because the API stores the active thermal artifact in PostgreSQL.

## Vercel + Render

Import `frontend/` into Vercel and set the server-side `WATTWISE_API_URL` to the public ASP.NET API origin. Do not expose the ML URL or service key to browser variables. Render services and a PostgreSQL database are described in the root `render.yaml`; check current plan availability and persistence limits before creating them. Enter bootstrap admin credentials and CORS origin in the Render dashboard; the blueprint generates and shares the ML service key. The free web-service preview references the ML service's public HTTPS hostname and protects all ML actions with that key; paid same-region services can instead use Render's private host port. Verify `/health` on both services and test login, building creation, and simulation after the services finish deploying.

This is deployment configuration only. No remote service was provisioned and no live URL or deployment result is claimed. The free database option is a preview configuration; use a durable managed database plan for real submissions or campus operation.
