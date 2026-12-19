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
`latest`. Each CD workflow deploys the existing image for its selected commit
SHA and updates only that service on the Linux host; it does not build an image.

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
| `SSH_USER` | SSH user with permission to run Docker |
| `SSH_PASSWORD` | Password for the SSH user |

The workflow uses SSH's `accept-new` host-key policy and its automatically
provided `GITHUB_TOKEN` to push to GHCR and authenticate the VPS when it pulls
the private images; no separate registry token is needed.

The VPS must have Docker Engine. The deploy user must be able to run Docker
without an interactive
password prompt. Containers bind only to `127.0.0.1`, leaving public TLS
termination to host Nginx.

If the Docker Compose plugin is unavailable on the VPS, the workflow copies the
runner's Compose executable into the deployment directory. The runner and VPS
must use the same OS and architecture.

## Deploy

Start **Actions > UI CI > Run workflow** or **Actions > API CI > Run workflow**
and select the branch to build. After that CI run succeeds, start the matching
**UI CD** or **API CD** workflow for the same commit. If the branch has moved
since CI ran, build the new commit before deploying it; CD fails if its image
has not been pushed. The UI image job uses the `Production` environment to
access its build variables.

On the first deployment, run **API CD** before **UI CD** so the UI's `/api` proxy can
reach the backend. Each workflow uploads `compose.yaml` and the appropriate
image tags to the shared deployment directory, then restarts only its own service.

Install the host Nginx examples from [`nginx/frontend`](nginx/frontend) and
[`nginx/backend`](nginx/backend) separately. Replace their example domains
with your real hostnames and provision the matching Certbot certificates
before enabling the SSL configurations. If you change either host-port
variable, update the corresponding Nginx `proxy_pass` port as well.
