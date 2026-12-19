# GitHub Actions CI/CD

The UI and API have separate CI and CD workflows:

| Workflow | Runs when |
| --- | --- |
| `UI CI` | Push or pull request to `main` affecting `Frontend/` |
| `API CI` | Push or pull request to `main` affecting `Backend/` |
| `UI CD` | Started manually from the Actions tab |
| `API CD` | Started manually from the Actions tab |

CI checks the frontend build, builds the API, and runs the backend test
projects. Each CD workflow builds and pushes only its own image to GitHub
Container Registry (GHCR), then updates only that service on the Linux host.
Images are tagged with the workflow commit SHA and `latest`; deployments use
the commit SHA.

`Backend/Testcase/api.Tests` is not included in API CI because its tests target
an older `IImageToPdfService` and controller API and currently do not compile.

## Configure GitHub Actions

In the repository, open **Settings > Secrets and variables > Actions** and add
these repository variables:

| Variable | Required | Description |
| --- | --- | --- |
| `DEPLOY_HOST` | Yes | VPS hostname or IPv4 address |
| `DEPLOY_USER` | Yes | SSH user with permission to run Docker Compose |
| `DEPLOY_PATH` | Yes | Absolute deployment directory, such as `/opt/docconvert` |
| `FRONTEND_HOST_PORT` | No | Host loopback port for frontend; defaults to `7005` |
| `BACKEND_HOST_PORT` | No | Host loopback port for API; defaults to `7006` |

Add these repository secrets:

| Secret | Description |
| --- | --- |
| `DEPLOY_SSH_KEY` | Private SSH key authorized for `DEPLOY_USER` |
| `DEPLOY_KNOWN_HOSTS` | Verified SSH host-key line(s) for `DEPLOY_HOST` |

Obtain the host key with `ssh-keyscan -H <host>` and verify its fingerprint
against a trusted source before saving it. The workflow uses its automatically
provided `GITHUB_TOKEN` to push to GHCR and to authenticate the VPS when it
pulls the private images; no separate registry token is needed.

The VPS must have Docker Engine and either the Docker Compose plugin or the
standalone `docker-compose` command installed. The
deploy user must be able to run `docker` and at least one Compose command
without an interactive
password prompt. Containers bind only to `127.0.0.1`, leaving public TLS
termination to host Nginx.

If neither Compose command is available to the deploy user, install Compose on
the VPS, not the GitHub Actions runner. For Ubuntu with Docker's official
APT repository configured, run:

```sh
sudo apt-get update
sudo apt-get install docker-compose-plugin
docker compose version
```

Verify `docker compose version` or `docker-compose --version` as the SSH deploy
user. If the package is unavailable or the host uses another distribution,
follow Docker's [Compose installation instructions](https://docs.docker.com/compose/install/linux/).

## Deploy

After CI passes, start **Actions > UI CD > Run workflow** or
**Actions > API CD > Run workflow** and select the branch to deploy. On the
first deployment, run **API CD** before **UI CD** so the UI's `/api` proxy can
reach the backend. Each workflow uploads `compose.yaml` and the appropriate
image tags to `DEPLOY_PATH`, then restarts only its own service.

Install the host Nginx examples from [`nginx/frontend`](nginx/frontend) and
[`nginx/backend`](nginx/backend) separately. Replace their example domains
with your real hostnames and provision the matching Certbot certificates
before enabling the SSL configurations. If you change either host-port
variable, update the corresponding Nginx `proxy_pass` port as well.
