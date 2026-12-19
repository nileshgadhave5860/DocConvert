# GitHub Actions CI/CD

The UI and API have separate CI and CD workflows:

| Workflow | Runs when |
| --- | --- |
| `UI CI` | Started manually from the Actions tab |
| `API CI` | Started manually from the Actions tab |
| `UI CD` | Started manually from the Actions tab |
| `API CD` | Started manually from the Actions tab |

CI checks the frontend build, builds the API, and runs the backend test
projects. After the checks pass, each CI workflow builds and pushes its image
to GitHub Container Registry (GHCR), tagged with the workflow commit SHA and
`latest`. UI CD runs UI CI first to publish the selected commit's image.
API CD deploys an existing image for its selected commit SHA. Each CD workflow
updates only its own service on the Linux host.

`Backend/Testcase/api.Tests` is not included in API CI because its tests target
an older `IImageToPdfService` and controller API and currently do not compile.

## Configure GitHub Actions

In the repository, open **Settings > Secrets and variables > Actions** and add
these repository variables:

| Variable | Required | Description |
| --- | --- | --- |
| `API_DEPLOY_PATH` | Yes | Absolute deployment directory, such as `/opt/docconvert` |
| `WEB_DEPLOY_PATH` | Yes | Same directory as `API_DEPLOY_PATH`, so both services share a network |
| `UI_HOST_PORT` | No | Host loopback port for frontend; defaults to `7005` |
| `API_HOST_PORT` | No | Host loopback port for API; defaults to `7006` |

Add these repository secrets:

| Secret | Description |
| --- | --- |
| `SSH_HOST` | VPS hostname or IPv4 address |
| `SSH_USER` | Root SSH user with permission to run Docker and configure Nginx |
| `SSH_PASSWORD` | Password for the SSH user |

The workflow uses SSH's `accept-new` host-key policy and its automatically
provided `GITHUB_TOKEN` to push to GHCR and authenticate the VPS when it pulls
the private images; no separate registry token is needed.

The VPS must have Docker Engine and a running, systemd-managed Nginx installation
with `sites-available` and `sites-enabled` directories. Containers bind only to
`127.0.0.1`, leaving public TLS termination to host Nginx.

If the Docker Compose plugin is unavailable on the VPS, the workflow copies the
runner's Compose executable into the deployment directory. The runner and VPS
must use the same OS and architecture.

## Deploy

Start **Actions > UI CD > Run workflow** and select the branch to build and
deploy. For the API, start **Actions > API CI > Run workflow** and select the
branch to build. After CI succeeds, start **API CD** for the same commit. If the
branch has moved since API CI ran, build the new commit before deploying it;
API CD fails if its image has not been pushed. The UI image job uses the
`Production` environment to access its build variables.

On the first deployment, run **API CD** before **UI CD** so the UI's `/api` proxy can
reach the backend. Each workflow uploads `compose.yaml` and the appropriate
image tags to the shared deployment directory, then restarts only its own service.

Each CD workflow installs and enables its own Nginx site from
[`nginx/frontend`](nginx/frontend) or [`nginx/backend`](nginx/backend), using
the corresponding host-port variable. Before deploying, provision existing
Certbot certificates for `docconvert.mastercode.in` and
`apidocconvert.mastercode.in`, including Certbot's Nginx SSL options and DH
parameters. The workflows create `docconvert-frontend` or `docconvert-backend`
only if missing, enable the site, check the configuration and reload Nginx.
Existing site files are left unchanged, so update them manually if their proxy
ports need to change. An invalid configuration or failed reload removes only
the site files or links created during that deployment.
