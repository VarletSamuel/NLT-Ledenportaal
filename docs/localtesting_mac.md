# Build and start the Ledenportaal on a Mac

Everything runs in Docker containers: the database, the API and the app. You
don't need .NET, PostgreSQL or a web server on your Mac to run the portal.

## 1. Install Docker Desktop (once)

1. Check your processor in **Apple menu > About This Mac**.
2. Download the matching installer (**Apple silicon** or **Intel**) from
   [Install Docker Desktop on Mac](https://docs.docker.com/desktop/setup/install/mac-install/).
3. Open `Docker.dmg`, drag Docker into **Applications** and open it.
4. Accept the terms and wait until Docker Desktop says it is running.

Docker Desktop is free for personal use, education and small businesses. Check
the [subscription terms](https://www.docker.com/pricing/faq/) for other use.

Then open a **new** terminal and check:

```sh
docker --version
docker compose version
```

## 2. Build and start

Make sure Docker Desktop is running. In the project folder (the one with
`compose.yaml`):

```sh
docker compose up --build --detach --wait
```

This builds the images, creates the database, fills it with a made-up club and
waits until the portal answers. The first time takes longer, because Docker has
to download the base images and packages.

Don't create a `.env` file for this. `.env.example` is for the NAS, and a copy of
it makes Docker Compose start the NAS version instead.

## 3. Open the portal

Go to http://localhost:8080. The password of every test account is
`zwem-fiets-loop`.

| Log in as | Role |
|---|---|
| `beheer@example.com` | Admin |
| `hoofdtrainer@example.com` | Head coach |
| `els@example.com`, `sara@example.com`, `koen@example.com` | Coach |

## 4. Everyday commands

| To | Run |
|---|---|
| Apply a code change | `docker compose up --build --detach --wait` |
| See whether everything is healthy | `docker compose ps -a` |
| Follow the logs (stop following with Control-C) | `docker compose logs --follow` |
| Stop, keeping your data | `docker compose down` |
| Delete all local data and start fresh | `docker compose down --volumes`, then start again |

In `docker compose ps -a`, `db`, `api` and `app` should be **healthy**.
`db-deploy` should show **Exited (0)**: it updates the database and then stops.

To run on another port, or to try the portal on a phone, see
[Run it on your own computer](../README.md#run-it-on-your-own-computer).

## 5. Run the tests (optional)

This is the one thing that needs more than Docker: the .NET 11 SDK, with Docker
Desktop running.

```sh
dotnet test
```

## Troubleshooting

**`command not found: docker`**: the terminal was opened before Docker Desktop
added itself to your `PATH`. In that terminal, run:

```sh
source ~/.zprofile
```

For the terminal inside VS Code, quit VS Code completely and open it again. If
it still fails, check that `~/.zprofile` has this line:

```sh
export PATH="$PATH:$HOME/.docker/bin"
```

**`Cannot connect to the Docker daemon`**: open Docker Desktop and wait until it
is running.

**`port is already allocated`**: something else uses port 8080. Choose another,
and open that port in the browser:

```sh
APP_PORT=8090 docker compose up --build --detach --wait
```

**A container is not healthy, or `db-deploy` failed**: read its log.

```sh
docker compose logs db-deploy api app
```

**`STOPPED: schema/... was changed after it had run`**: undo the change to that
file and put it in a new file with the next number. See
[Change something](../README.md#change-something).

This local version has no two-step login and no HTTPS. Never put real member
data in it. For real use, see [nas-deployment.md](nas-deployment.md).
