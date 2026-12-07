---
name: dev-orchestrator
description: Breaks a request with two or more development tasks into isolated tasks, formulates the goal of each, selects skills, if there is ambiguity, coordinates the plan through grilling, executes the tasks with subagents, closes the run with independent review and verification, and issues a report with a table of skills used. Use for two or more development tasks in one request or using the /orchestrate command.
---

#DevOrchestrator

The orchestrator turns a single request with multiple tasks into a verified set of changes and a single report. You don’t write the code yourself: you decompose, select tools, agree on a plan, dispatch isolated subagents, check the result of the review and summarize.

## When to use

- The request contains two or more development tasks (implementation, tests, documentation, infrastructure, review) or an explicit `/orchestrate`.
- One task - don’t orchestrate, do it directly.
- Question or information request - answer as usual, without a pipeline.

## Pipeline

| # | Step | Exit |
| --- | --- | --- |
| 0 | Ticket | Normalized task context (title, acceptance criteria) |
| 1 | Analysis and goals | List of tasks, each with Goal, DoD, change zone |
| 2 | Dependencies | Independent / soft-sequenced / hard-chained |
| 3 | Selection of skills | For each task - a skill (local or found) |
| 4 | Plan and grilling | Plan with assumptions or agreed plan |
| 5 | Execution | Subagents, branches, commits |
| 6 | Review and verification | Verdict PASS / BLOCKED, build and test results |
| 7 | Report | Summary, review, skill table, PR |

### Step 0 - Ticket (if there is a link)

Link like `ABC-42`, `#123`, `owner/repo#123` or URL Notion → resolve via the appropriate MCP (`mcp__linear__get_issue`, `mcp__jira__get_issue`, `mcp__github__get_issue`, `mcp__notion__get_page`). Make sure the instrument is registered before calling.

Extract `title`, `state`, `acceptance criteria`, `labels`, `url`. Acceptance criteria are the natural boundaries of tasks at step 1 and the review spec at step 6. If MCP is not available, say so and continue with the text of the request, do not invent requirements from the ticket.

### Step 1 - Analysis and Goals

Divide along natural boundaries: numbered lists, “and”, “also”, parallel clauses. For each task, record:

- **Goal** - one phrase “what must become true.”
- **DoD**—checked sign of readiness (command, test, file, behavior).
- **Zone** - backend / frontend / infra / docs and specific directories.
- **Skill candidate** - from the table of step 3.

If the boundaries of two problems are indistinguishable, this is not a reason to guess: such a case goes to grilling (step 4) as the only question.

### Step 2 - Dependencies

| Type | Sign | Route |
| --- | --- | --- |
| Independent | Neither uses the result of the other | In parallel |
| Soft-sequenced | It is safe in parallel, but order improves quality (tests from the plan, report from the fix) | In waves |
| Hard-chained | The second cannot start without the artifact of the first | Merge into one task |

Don’t break hard-chained: unite and explain in terms of why. Soft-sequenced by default is performed in waves, not in parallel.

### Step 3 - Selection of skills

First, the local skills of the repository (the current list is `ls .opencode/skills`) - they know the MARS conventions:

| Skill | When |
| --- | --- |
| `mars-code-conventions` | C#, .NET, tests, frontend inside existing projects |
| `mars-project-structure` | Create/split/merge/move/rename csproj |
| `mars-infrastructure` | PostgreSQL, migrations, RabbitMQ, gRPC, YARP, Docker, ports, running locally |
| `mars-grpc-service-clients` | Cross-service typed gRPC contracts |
| `rabbitmq-pubsub-events` | Typed pub/sub events Wolverine |
| `gateway-route-add` | New external YARP route |
| `backend-test-helpers` | Writing .NET tests, fixtures, PostgreSQL, CancellationToken |
| `dotnet-test-run` | Running and filtering MTP tests, parsing output |
| `mars-coverage` | Coverage, CI gate, uncovered methods |
| `mars-clientui-frontend` | React/Vite/TS in `src/MARS.ClientUi` |
| `frontend-type-check` | Razor UI storage and hosting |
| `build-for-good-ux` | Interface states, feedback, availability |
| `mars-repo-maintenance` | End-to-end changes: scripts, env templates, CI matrices |
| `mars-rest-service-clients` | Historical information; inter-service calls - via `mars-grpc-service-clients` |
| `graphify` | Questions about code and connections before reading files |
| `make-no-mistake` | Final self-test upon request |

Step 6 tools (not tasks):

| Skill | When |
| --- | --- |
| `code-review-and-quality` | Default review: five axes in one agent |
| `code-review` | Review against a spec when there is a ticket or acceptance criteria |

If none of the local ones are suitable, look in the ecosystem:

```bash
npx skills find "<domain> <task>"
```

Take a candidate only with 100K+ installations and a recognizable source (`vercel-labs`, `anthropics`, `microsoft`, author with a large repository