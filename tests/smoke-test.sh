#!/usr/bin/env bash
set -euo pipefail
API_URL="${API_URL:-http://localhost:5000}"
curl -fsS "$API_URL/health"
echo
tmp_file="$(mktemp --suffix=.txt)"
trap 'rm -f "$tmp_file"' EXIT
printf 'SmartDocPipeline smoke test\n' > "$tmp_file"
curl -i -X POST "$API_URL/api/documents" -F "file=@${tmp_file};type=text/plain"
