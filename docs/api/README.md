# API contract

[`outback-api.yml`](outback-api.yml) is the full contract: 35 operations with the permission each one needs, the
request and response shapes, and the possible errors. Open it in [Swagger Editor](https://editor.swagger.io), or run
the API and go to http://localhost:5080/openapi/v1.yaml.

The API owns the contract. The test `Exported_contract_matches_the_code` generates the file from the running code as
`services/backend/TestResults/outback-api.yml`, and fails if it differs from the one here. The checks on GitHub keep
the generated file as the build artifact `outback-api`.

After an API change, run the tests. This one fails and leaves the new file, so copy it here and commit it with the
change:

```bash
cp services/backend/TestResults/outback-api.yml docs/api/outback-api.yml
```

Sign-in, permissions and the `400`, `401` and `403` responses are added from the code in
[`Common/ApiContract.cs`](../../services/backend/src/Outback.Api/Common/ApiContract.cs). An endpoint declares only its own refusals, such as
`404` and `409`. The test cannot tell when one of those is forgotten: it only checks that the file matches what the
code declares.

The live telemetry hub, `/hubs/telemetry`, is SignalR and not part of OpenAPI. It sends the event `readings` every two
seconds, with the same shape as `GET /api/telemetry`.

## Errors

Every error is an [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) problem, sent as `application/problem+json`.
When there is a `detail`, it says what went wrong in a sentence.

| Status | When |
| --- | --- |
| `400` | The request is invalid, or a required note, gas reading or finding is missing |
| `401` | Not signed in, the session has ended, or the sign-in details are wrong |
| `403` | The role does not allow this, or the person raised the record themselves |
| `404` | No such record or action |
| `409` | The record's status does not allow this, or someone else saved it a moment ago |
| `429` | More than 30 questions to the assistant in 10 minutes |

A real response, to starting a work order that nobody has approved yet:

```http
POST /api/work-orders/{id}/start
Authorization: Bearer <token>
Content-Type: application/json

{}
```

```http
HTTP/1.1 409 Conflict
Content-Type: application/problem+json

{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "This work order is raised, so it cannot be started now.",
  "traceId": "00-19c38233e8e9d5d7ce518382e0363022-8454a84e31ee14e5-00"
}
```

When two people save the same record at the same moment, the second one gets a `409` with
`Someone else changed this record a moment ago. Reload it and try again.`
