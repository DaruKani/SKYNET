# Skynet Arena read-only run API

The public API is read-only. Use these three endpoints to inspect experiments.
The console's other routes manage servers and agents and are internal.

| GET endpoint | Response |
| --- | --- |
| [`/api/runs`](#list-runs) | Paginated summaries and a total |
| [`/api/runs/active`](#list-active-runs) | Full details of unfinished runs |
| [`/api/runs/{id}`](#read-one-run) | One run with matchups, results and activity |

## Conventions

Use the [dashboard's origin](README.md#local-data-and-hosting). The server
returns JSON with `Cache-Control: no-store` and UTC timestamps in ISO 8601.
Ignore unknown fields and use status codes and IDs for automation. Display
labels and error messages may change.

The console has no built-in authentication or cross-origin browser support.
Protect shared deployments with an authenticated reverse proxy. Run snapshots
can include local paths to executables, databases, decks and models.

## Quick start

With Arena running on its default port, open
[the latest ten runs](http://127.0.0.1:3000/api/runs?limit=10&offset=0)
or use curl. Replace the sample ID with a value from the list.

```sh
curl "http://127.0.0.1:3000/api/runs?limit=10&offset=0"
curl "http://127.0.0.1:3000/api/runs/42cc5a41-3b25-46e5-b010-9cf47c9a61ea"
```

## List runs

```http
GET /api/runs?limit=30&offset=0
```

Runs are ordered by creation time, newest first.

### Query parameters

| Parameter | Type | Default | Meaning |
| --- | --- | --- | --- |
| `limit` | integer | `30` | Number of records to return, from 1 to 100 |
| `offset` | integer | `0` | Number of records to skip, at least 0 |

### Example response

This example shows selected fields from a completed regression with one missing score.

```json
{
  "runs": [
    {
      "id": "42cc5a41-3b25-46e5-b010-9cf47c9a61ea",
      "kind": "regression",
      "status": "completed",
      "deckName": "Dragon",
      "matchupCount": 1,
      "totalGames": 100,
      "launchedGames": 100,
      "missingScores": 1
    }
  ],
  "total": 1
}
```

`total` counts all runs before pagination. Summaries include `deckName` and
`matchupCount`. Read the individual run for `matchups`, `observedGames` and
`events`. A completed run can still lack scores. Check `missingScores` before
comparing runs.

## List active runs

```http
GET /api/runs/active
```

Returns `{ "runs": RunDetail[] }` newest first across all configured servers,
or `{ "runs": [] }` when idle. Each entry has the same fields as an individual
run. Separate servers may have simultaneous runs.

| Status | Meaning |
| --- | --- |
| `preparing` | Preparing the environment |
| `running` | Running matches, or tag duels for tag experiments |
| `settling` | Waiting for final results after scheduling stops |
| `stopping` | Stopping the run |

## Read one run

```http
GET /api/runs/{id}
```

Returns `{ "run": RunDetail }` on success or HTTP 404 for an unknown ID.
For example, the following excerpt shows a completed matchup with 99 of
100 requested matches scored.

```json
{
  "run": {
    "id": "42cc5a41-3b25-46e5-b010-9cf47c9a61ea",
    "status": "completed",
    "observedGames": 99,
    "missingScores": 1,
    "matchups": [
      {
        "label": "Dragon",
        "targetGames": 100,
        "observedGames": 99,
        "currentWinRate": 0.5555555555555556,
        "competitors": [
          { "slot": 1, "source": "current", "win": 55, "lose": 44, "flee": 0 },
          { "slot": 2, "source": "old", "win": 44, "lose": 55, "flee": 0 }
        ]
      }
    ]
  }
}
```

### Run fields

Regression, Challenge and Ranking count best-of-three matches in `M#` rooms.
Tag counts launches in `T#` rooms and has no win rates. Scores come from
the dedicated server's cumulative rankings. `config.windbots` stores the
`current` and `old` runtime snapshots. Local and remote WindBot have HTTP
endpoints. Native SKYNET uses `endpoint: null` with its frozen profile settings.

| Field | Type | Meaning |
| --- | --- | --- |
| `id` | string | Run UUID |
| `note` | string | User note, empty by default |
| `kind` | string | `regression`, `challenge`, `ranking` or compatible WindBot `tag` experiment |
| `status` | string | Current run status |
| `srvproId` | string | ID of the selected SRVPro instance |
| `config` | object | Environment and selection snapshot saved when the run was created |
| `gamesPerMatchup` | integer | Planned matches per deck or opponent; 0 for ranking/tag experiments |
| `totalGames` | integer | Planned total matches; 0 for open-ended ranking/tag experiments |
| `launchedGames` | integer | Number of scheduled matches, or tag duels for tag experiments |
| `observedGames` | integer | Matches confirmed from cumulative rankings. Tag duels have no scores. |
| `missingScores` | integer \| null | Sum of score shortfalls per matchup in completed regressions and challenges. Other runs return `null`. |
| `roomCount` | integer | Most recently queried SRVPro room count |
| `createdAt` | string | Creation time |
| `startedAt` | string \| null | Start time |
| `finishedAt` | string \| null | Finish time |
| `latestRankAt` | string \| null | Time of the latest successful ranking query |
| `stopReason` | string \| null | Stop or completion reason |
| `error` | string \| null | Failure details |
| `matchups` | array | Deck or pairing statistics |
| `events` | array | Up to 30 recent activity events and 70 recent match launches, in chronological order |
| `challengeTargetFlee` | integer | Cumulative disconnects for the challenger in Challenge runs |

These statuses end a run.

| Status | Meaning |
| --- | --- |
| `completed` | Completed normally |
| `stopped` | Stopped by the user |
| `failed` | See `error` for the cause |
| `interrupted` | Interrupted, for example by an Arena process restart |

### Matchup fields

| Field | Type | Meaning |
| --- | --- | --- |
| `id` | integer | Matchup record ID |
| `label` | string | Display name of the deck or opponent |
| `aiLevel` | integer \| null | AI level, or `null` when unavailable |
| `targetGames` | integer | Planned matches, 0 for open-ended ranking/tag experiments |
| `launchedGames` | integer | Number of scheduled matches, or tag-duel appearances for this deck in tag experiments |
| `observedGames` | integer | Confirmed matches with a win or loss |
| `currentWinRate` | number | First participant's win rate as a fraction from 0 to 1 |
| `competitors` | array | Participant statistics |

The denominator of `currentWinRate` includes only wins by the two sides, excluding `flee`. For example, `0.5946` means approximately `59.46%`. The field is `0` when there are no decided matches.

### Participant fields

| Field | Type | Meaning |
| --- | --- | --- |
| `id` | integer | Participant record ID |
| `slot` | integer | Matchup slot, 1 or 2 |
| `source` | string | Participant source, such as `current`, `old`, `target` or `opponent` |
| `deck` | string | WindBot deck name or SKYNET profile ID |
| `botLabel` | string | Bot display name |
| `rankName` | string | Name used in the SRVPro rankings |
| `dialog` | string \| null | WindBot dialogue resource, `null` for native SKYNET |
| `executionMode` | string | `local`, `remote` or `skynet` |
| `endpointHost` | string | WindBot host, or compatibility metadata for native SKYNET |
| `endpointPort` | integer | WindBot port, or compatibility metadata for native SKYNET |
| `win` | integer | Wins |
| `lose` | integer | Losses |
| `flee` | integer | Abnormal disconnect count, tracked separately and excluded from the win-rate denominator |
| `combo` | integer | Combo statistic returned by SRVPro |
| `games` | integer | `win + lose` |

Regression lists candidate first and baseline second. Challenge lists the
challenger first and its opponent second. Ranking normally has one participant
per matchup. Tag is limited to WindBot.

## Error responses

Check the HTTP status before interpreting the JSON. An unknown ID returns HTTP 404.

```json
{
  "error": "Test run not found"
}
```

| Status code | Meaning |
| --- | --- |
| `200` | Query succeeded |
| `404` | Requested run does not exist |
| `500` | Internal Arena error |
