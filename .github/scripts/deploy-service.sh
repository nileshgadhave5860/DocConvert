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

: "${SSH_HOST:?Set the SSH_HOST Actions secret}"
: "${SSH_USER:?Set the SSH_USER Actions secret}"
: "${SSH_PASSWORD:?Set the SSH_PASSWORD Actions secret}"
: "${DEPLOY_PATH:?Set the API_DEPLOY_PATH or WEB_DEPLOY_PATH Actions variable}"
: "${GHCR_TOKEN:?GitHub Container Registry token is required}"
: "${GHCR_USER:?GitHub Container Registry username is required}"
: "${IMAGE_TAG:?Image tag is required}"

[[ "$SSH_HOST" =~ ^[A-Za-z0-9.-]+$ ]] || {
  echo "SSH_HOST must be a hostname or IPv4 address."
  exit 1
}
[[ "$SSH_USER" =~ ^[A-Za-z_][A-Za-z0-9_-]*$ ]] || {
  echo "SSH_USER contains unsupported characters."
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

env_file="$RUNNER_TEMP/docconvert.env"
trap 'rm -f "$env_file"' EXIT

printf 'BACKEND_IMAGE=%s:%s\nFRONTEND_IMAGE=%s:%s\nBACKEND_HOST_PORT=%s\nFRONTEND_HOST_PORT=%s\n' \
  "$backend_image" "$backend_tag" \
  "$frontend_image" "$frontend_tag" \
  "$BACKEND_HOST_PORT" "$FRONTEND_HOST_PORT" > "$env_file"

ssh_options=(
  -o StrictHostKeyChecking=accept-new
)
remote="$SSH_USER@$SSH_HOST"

if ! command -v sshpass >/dev/null 2>&1; then
  sudo apt-get update -qq
  sudo apt-get install -y -qq sshpass
fi

export SSHPASS="$SSH_PASSWORD"
compose_mode="$(sshpass -e ssh "${ssh_options[@]}" "$remote" \
  'if ! command -v docker >/dev/null 2>&1; then
    echo "Docker is not installed or not available to the deploy user." >&2
    exit 1
  fi
  if docker compose version >/dev/null 2>&1; then
    echo plugin
  else
    uname -sm
  fi')"
sshpass -e ssh "${ssh_options[@]}" "$remote" "mkdir -p '$DEPLOY_PATH'"
compose_command="docker compose"
if [[ "$compose_mode" != plugin ]]; then
  if [[ "$compose_mode" != "$(uname -sm)" ]]; then
    echo "Cannot copy Docker Compose: runner and deployment host platforms differ." >&2
    exit 1
  fi
  compose_binary="$(docker info --format '{{range .ClientInfo.Plugins}}{{if eq .Name "compose"}}{{.Path}}{{end}}{{end}}')"
  if [[ ! -f "$compose_binary" ]]; then
    echo "Docker Compose is unavailable on the runner." >&2
    exit 1
  fi
  sshpass -e scp "${ssh_options[@]}" "$compose_binary" "$remote:$DEPLOY_PATH/.docker-compose"
  sshpass -e ssh "${ssh_options[@]}" "$remote" \
    "chmod 755 '$DEPLOY_PATH/.docker-compose' && '$DEPLOY_PATH/.docker-compose' version"
  compose_command="./.docker-compose"
fi
sshpass -e scp "${ssh_options[@]}" compose.yaml "$remote:$DEPLOY_PATH/compose.yaml"
sshpass -e scp "${ssh_options[@]}" "$env_file" "$remote:$DEPLOY_PATH/.env"

printf '%s' "$GHCR_TOKEN" | sshpass -e ssh "${ssh_options[@]}" "$remote" \
  "docker login ghcr.io --username '$GHCR_USER' --password-stdin && cd '$DEPLOY_PATH' && $compose_command pull '$service' && $compose_command up -d --no-deps '$service'"

if [[ "$service" == backend ]]; then
  host_port="$BACKEND_HOST_PORT"
else
  host_port="$FRONTEND_HOST_PORT"
fi
nginx_template="$DEPLOY_PATH/.nginx-$service.conf"
sshpass -e scp "${ssh_options[@]}" "nginx/$service" "$remote:$nginx_template"
sshpass -e ssh "${ssh_options[@]}" "$remote" \
  "bash -s -- '$service' '$host_port' '$nginx_template'" < .github/scripts/configure-nginx.sh
