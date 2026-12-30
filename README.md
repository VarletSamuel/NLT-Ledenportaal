# NLT-Ledenportaal

The member portal of No Limit Team, a triathlon club. It keeps the whole sporting career of every member: groups and coaches per season, tests with their progress over the years, competitions, trajectory and feedback. The head coach turns that into a PDF report and mails it to the member and the parents.

The portal itself is in Dutch.

| Read this | For |
|---|---|
| [docs/handleiding-trainers.md](docs/handleiding-trainers.md) | Coaches (Dutch) |
| [docs/handleiding-beheer.md](docs/handleiding-beheer.md) | Head coach and admins (Dutch) |
| [docs/privacy.md](docs/privacy.md) | What the club has to arrange itself for the GDPR (Dutch) |
| [docs/nas-deployment.md](docs/nas-deployment.md) | Installing, updating, backing up and restoring on the NAS |
| [docs/localtesting_mac.md](docs/localtesting_mac.md) | Building and starting the portal on a Mac |

## Run it on your own computer

You only need Docker. In this folder:

```sh
docker compose up --build
```

Open http://localhost:8080. The portal is filled with a made-up club. The password of every account is `zwem-fiets-loop`.

| Log in as | Role |
|---|---|
| `beheer@example.com` | Admin |
| `hoofdtrainer@example.com` | Head coach |
| `els@example.com`, `sara@example.com`, `koen@example.com` | Coach |

- **Stop:** Control-C, or `docker compose down`. Your data stays.
- **Start again with fresh test data:** `docker compose down --volumes`, then start it again.
- **Try it on a phone in the same network:** start it with `APP_ADDRESS=0.0.0.0 docker compose up --build` and open `http://<address of your computer>:8080`. Do this only on a network you trust, because anyone can read the test logins above.
- **Another port:** `APP_PORT=8090 docker compose up --build`.

This version has no two-step login and no HTTPS, so never use it for real members. The version for real use is `compose.nas.yaml`.

## Who may do what

| | Coach | Head coach | Admin |
|---|---|---|---|
| See members, tests, competitions, trajectory and feedback | Own groups of this season | Everyone | Everyone |
| Add tests, results and feedback | Own groups | Yes | Yes |
| Change them | Only their own, for 24 hours | Yes | Yes |
| Delete them | No | Yes | Yes |
| Manage members, groups, seasons and trajectory; make reports | No | Yes | Yes |
| Manage users, see the log | No | No | Yes |
| Two-step login | No | Yes | Yes |

The roles member and parent exist for later. They can't log in yet.

## How it is built

```
data/   the SQL files that build the database, and the scripts that deploy, back up and restore it
api/    Ledenportaal.Api      ASP.NET Core
        Ledenportaal.Shared   rules and calculations, used by both the API and the app
        Ledenportaal.Tests    tests of the API against a real database
app/    Ledenportaal.App      Blazor WebAssembly, and the settings of its web server
```

| Container | What it does |
|---|---|
| `app` | Web server (nginx). Sends the app to the browser and passes `/api` on. The only one that can be reached from outside |
| `api` | Checks who may do what, reads and writes the data, makes the PDF reports |
| `db` | PostgreSQL. The data is in a volume, so it survives updates |
| `db-deploy` | Runs the SQL files that are new, then stops |
| `backup` | Only on the NAS: a backup every night |

## Change something

**API or app:** change the code and run `docker compose up --build` again.

**Structure of the database:** add a file with the next number to `data/schema`, such as `011_attendance.sql`. Never change a file that has already run; the deployment stops if you do. The next start runs the new file, both locally and on the NAS.

**Fixed lists**, such as test types or stages of the trajectory: change `data/reference/001_lists.sql`. It runs again whenever it changed.

**Tests:** `dotnet test`. This needs the .NET 11 SDK and a running Docker, because the tests build a temporary database from the same SQL files.

## Licences

- The reports are made with [QuestPDF](https://www.questpdf.com/license/), whose Community licence is free for organisations with less than 1 million dollars of revenue a year.
- The fonts Barlow Semi Condensed and Lato are under the SIL Open Font License.
- The logo belongs to No Limit Team.
