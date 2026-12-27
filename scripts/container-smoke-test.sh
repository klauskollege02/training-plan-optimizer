#!/usr/bin/env bash
set -Eeuo pipefail

image="${1:-training-plan-optimizer:ci}"
container_name="training-plan-optimizer-smoke-$$"
data_dir="$(mktemp -d)"
failed=0

cleanup() {
  status=$?
  if [[ $status -ne 0 ]]; then
    echo "Container smoke test failed; container logs follow:" >&2
    docker logs "$container_name" 2>&1 || true
  fi
  docker rm -f "$container_name" >/dev/null 2>&1 || true
  rm -rf "$data_dir"
  exit "$status"
}
trap cleanup EXIT

# The container runs as a non-root user; this isolated bind mount must be writable.
chmod 0777 "$data_dir"
docker run --detach --name "$container_name" \
  --publish 127.0.0.1::8080 \
  --env DataDirectory=/var/lib/training-plan-optimizer \
  --volume "$data_dir:/var/lib/training-plan-optimizer" \
  "$image" >/dev/null

binding="$(docker port "$container_name" 8080/tcp | head -n1)"
port="${binding##*:}"
base_url="http://127.0.0.1:$port"

ready=false
for attempt in $(seq 1 30); do
  if curl --fail --silent "$base_url/health" >/dev/null; then
    ready=true
    break
  fi
  sleep 1
done
if [[ "$ready" != true ]]; then
  echo "Container did not become healthy at $base_url/health" >&2
  exit 1
fi
echo "PASS: /health"

version="$(curl --fail --silent --show-error "$base_url/version")"
jq -e '.version != null and (.version | length > 0)' <<<"$version" >/dev/null
echo "PASS: /version ($version)"

home="$(curl --fail --silent --show-error "$base_url/")"
grep -q 'Muscle coverage' <<<"$home"
grep -q 'Complementary exercises' <<<"$home"
grep -q 'data-muscle' <<<"$home"
echo "PASS: / serves the interactive editor and its coverage UI"

plan="$(curl --fail --silent --show-error \
  -H 'Content-Type: application/json' \
  -d '{"name":"Container smoke test"}' \
  "$base_url/api/plans")"
plan_id="$(jq -er '.id' <<<"$plan")"

session="$(curl --fail --silent --show-error \
  -H 'Content-Type: application/json' \
  -d '{"name":"Upper body"}' \
  "$base_url/api/plans/$plan_id/sessions")"
session_id="$(jq -er '.id' <<<"$session")"

curl --fail --silent --show-error -X POST \
  "$base_url/api/plans/$plan_id/sessions/$session_id/exercises/machine-chest-press-seated" \
  >/dev/null

coverage="$(curl --fail --silent --show-error \
  "$base_url/api/plans/$plan_id/sessions/$session_id/coverage")"
jq -e '[.muscles[] | select(.muscleId == "upper-chest")][0].coverage > 0' \
  <<<"$coverage" >/dev/null
echo "PASS: same-origin API creates a plan and session, adds a catalog exercise, and reports session coverage"
