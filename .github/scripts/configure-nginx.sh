#!/usr/bin/env bash
set -euo pipefail

service="${1:?Service is required}"
port="${2:?Host port is required}"
template="${3:?Nginx template is required}"

case "$service" in
  backend)
    domain=apidocconvert.mastercode.in
    default_port=7006
    ;;
  frontend)
    domain=docconvert.mastercode.in
    default_port=7005
    ;;
  *)
    echo "Unsupported service: $service" >&2
    exit 1
    ;;
esac

[[ "$port" =~ ^[0-9]+$ ]] || { echo "Host port must be numeric." >&2; exit 1; }
[[ "$(id -u)" == 0 ]] || { echo "Nginx configuration requires the root deploy user." >&2; exit 1; }
command -v nginx >/dev/null || { echo "Nginx is not installed." >&2; exit 1; }
command -v systemctl >/dev/null || { echo "systemctl is required to reload Nginx." >&2; exit 1; }
systemctl is-active --quiet nginx || { echo "Nginx must already be running." >&2; exit 1; }
[[ -d /etc/nginx/sites-available && -d /etc/nginx/sites-enabled ]] || {
  echo "Nginx sites-available and sites-enabled directories are required." >&2
  exit 1
}
available="/etc/nginx/sites-available/docconvert-$service"
enabled="/etc/nginx/sites-enabled/docconvert-$service"
[[ ! -L "$available" && ( ! -e "$available" || -f "$available" ) ]] || {
  echo "Refusing to replace non-regular site file $available." >&2
  exit 1
}
if [[ -e "$enabled" || -L "$enabled" ]]; then
  [[ -L "$enabled" && "$(readlink -f "$enabled")" == "$available" ]] || {
    echo "Refusing to replace an unrelated enabled site at $enabled." >&2
    exit 1
  }
fi

if [[ -f "$available" && -L "$enabled" ]]; then
  echo "Nginx site for $domain already exists and is enabled; leaving it unchanged."
  exit 0
fi

new_config=""
created_config=0
created_link=0
reload_attempted=0
cleanup() {
  result=$?
  trap - EXIT
  restored=1
  if (( result != 0 && (created_config || created_link) )); then
    echo "Restoring the previous Nginx site configuration." >&2
    if (( created_config )) && ! rm -f -- "$available"; then
      echo "Failed to remove $available." >&2
      restored=0
    fi
    if (( created_link )) && ! rm -f -- "$enabled"; then
      echo "Failed to remove $enabled." >&2
      restored=0
    fi
    if (( reload_attempted && restored )); then
      if ! nginx -t || ! systemctl reload nginx; then
        echo "Failed to reload Nginx after restoring the previous configuration." >&2
      fi
    fi
  fi
  if [[ -n "$new_config" ]]; then rm -f -- "$new_config"; fi
  exit "$result"
}
trap cleanup EXIT

if [[ ! -f "$available" ]]; then
  [[ -r "/etc/letsencrypt/live/$domain/fullchain.pem" && -r "/etc/letsencrypt/live/$domain/privkey.pem" ]] || {
    echo "Existing TLS certificate and key are required for $domain." >&2
    exit 1
  }
  grep -Fq "proxy_pass http://127.0.0.1:$default_port;" "$template" || {
    echo "Nginx template does not contain the expected proxy port." >&2
    exit 1
  }
  new_config="$(mktemp "${available}.new.XXXXXX")"
  sed "s/127[.]0[.]0[.]1:$default_port/127.0.0.1:$port/g" "$template" > "$new_config"
  chmod 644 "$new_config"
  mv -f -- "$new_config" "$available"
  created_config=1
fi
if [[ ! -L "$enabled" ]]; then
  ln -s "$available" "$enabled"
  created_link=1
fi

if ! output="$(nginx -t 2>&1)"; then
  printf '%s\n' "$output" >&2
  exit 1
fi
printf '%s\n' "$output"
if [[ "$output" == *"conflicting server name \"$domain\""* ]]; then
  echo "Another enabled Nginx site already uses $domain." >&2
  exit 1
fi
reload_attempted=1
systemctl reload nginx
echo "Enabled Nginx site for $domain."
