#!/usr/bin/env bash
set -euo pipefail

service="${1:-}"
case "$service" in
  backend|frontend) ;;
  *)
    echo "Usage: deploy-service.sh backend|frontend"
    exit 2
    ;;
esac

: "${DEPLOY_HOST:?Set the DEPLOY_HOST Actions variable}"
: "${DEPLOY_USER:?Set the DEPLOY_USER Actions variable}"
: "${DEPLOY_PATH:?Set the DEPLOY_PATH Actions variable}"
: "${DEPLOY_SSH_KEY:?Set the DEPLOY_SSH_KEY Actions secret}"
: "${DEPLOY_KNOWN_HOSTS:?Set the DEPLOY_KNOWN_HOSTS Actions secret}"
: "${GHCR_TOKEN:?GitHub Container Registry token is required}"
: "${GHCR_USER:?GitHub Container Registry username is required}"
: "${IMAGE_TAG:?Image tag is required}"

[[ "$DEPLOY_HOST" =~ ^[A-Za-z0-9.-]+$ ]] || {
  echo "DEPLOY_HOST must be a hostname or IPv4 address."
  exit 1
}
[[ "$DEPLOY_USER" =~ ^[A-Za-z_][A-Za-z0-9_-]*$ ]] || {
  echo "DEPLOY_USER contains unsupported characters."
  exit 1
}
[[ "$DEPLOY_PATH" =~ ^/[A-Za-z0-9._/-]+$ ]] || {
  echo "DEPLOY_PATH must be an absolute path without spaces."
  exit 1
}
[[ "$DEPLOY_PATH" != *"/../"* && "$DEPLOY_PATH" != */.. ]] || {
  echo "DEPLOY_PATH must not contain parent-directory segments."
  exit 1
}

FRONTEND_HOST_PORT="${FRONTEND_HOST_PORT:-7005}"
BACKEND_HOST_PORT="${BACKEND_HOST_PORT:-7006}"
[[ "$FRONTEND_HOST_PORT" =~ ^[0-9]+$ ]] || {
  echo "FRONTEND_HOST_PORT must be numeric."
  exit 1
}
[[ "$BACKEND_HOST_PORT" =~ ^[0-9]+$ ]] || {
  echo "BACKEND_HOST_PORT must be numeric."
  exit 1
}

repository="$(printf '%s' "$GITHUB_REPOSITORY" | tr '[:upper:]' '[:lower:]')"
backend_image="ghcr.io/${repository}-backend"
frontend_image="ghcr.io/${repository}-frontend"
backend_tag=latest
frontend_tag=latest
if [[ "$service" == backend ]]; then
  backend_tag="$IMAGE_TAG"
else
  frontend_tag="$IMAGE_TAG"
fi

key_file="$RUNNER_TEMP/docconvert-deploy-key"
known_hosts_file="$RUNNER_TEMP/docconvert-known-hosts"
env_file="$RUNNER_TEMP/docconvert.env"
trap 'rm -f "$key_file" "$known_hosts_file" "$env_file"' EXIT

printf '%s\n' "$DEPLOY_SSH_KEY" > "$key_file"
printf '%s\n' "$DEPLOY_KNOWN_HOSTS" > "$known_hosts_file"
chmod 600 "$key_file" "$known_hosts_file"

printf 'BACKEND_IMAGE=%s:%s\nFRONTEND_IMAGE=%s:%s\nBACKEND_HOST_PORT=%s\nFRONTEND_HOST_PORT=%s\n' \
  "$backend_image" "$backend_tag" \
  "$frontend_image" "$frontend_tag" \
  "$BACKEND_HOST_PORT" "$FRONTEND_HOST_PORT" > "$env_file"

ssh_options=(
  -i "$key_file"
  -o BatchMode=yes
  -o IdentitiesOnly=yes
  -o StrictHostKeyChecking=yes
  -o "UserKnownHostsFile=$known_hosts_file"
)
remote="$DEPLOY_USER@$DEPLOY_HOST"

ssh "${ssh_options[@]}" "$remote" "mkdir -p '$DEPLOY_PATH'"
scp "${ssh_options[@]}" compose.yaml "$remote:$DEPLOY_PATH/compose.yaml"
scp "${ssh_options[@]}" "$env_file" "$remote:$DEPLOY_PATH/.env"

printf '%s' "$GHCR_TOKEN" | ssh "${ssh_options[@]}" "$remote" \
  "docker login ghcr.io --username '$GHCR_USER' --password-stdin && cd '$DEPLOY_PATH' && docker compose pull '$service' && docker compose up -d --no-deps '$service'"
