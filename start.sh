#!/usr/bin/env sh
set -eu
cd "$(dirname "$0")"
command -v docker >/dev/null 2>&1 || { echo "Docker is required. Install/start it separately, then retry." >&2; exit 1; }
[ -f .env ] || { echo "Copy .env.example to .env, replace all sample values, and retry." >&2; exit 1; }
docker compose -f docker-compose.yml up --build
