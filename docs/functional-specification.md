# Gizmo.AI — Functional Specification (Stage 3 Draft)

> **Status: draft for user approval — not for publication.**
> This is the common functional specification for the Gizmo AI capability. It states
> requirements and behavior common to all participating repositories; per-repository
> work assignment is a later stage and out of scope here. This draft supersedes no
> approved design; the existing proof-of-concept is evidence of feasibility, not an
> approved specification.

Evidence labels used throughout:

| Label | Meaning |
| --- | --- |
| **[Confirmed]** | Confirmed requirement from the customer direction of Nov 26 2026. Not negotiable in later stages without a new decision. |
| **[Implemented]** | Exists in current code, with its verification status stated. Describes today, not a requirement. |
| **[Proposal]** | A recommendation derived from confirmed requirements and existing mechanisms. Not yet agreed. |
| **[Open]** | An unresolved decision. Listed for approval; must not be silently defaulted during implementation. |

---

## 1. Purpose and scope

- **[Confirmed]** Gizmo.AI is the server-side AI capability of Gizmo: it connects
  Gizmo's own conversations to large language model (LLM) providers, contributes AI
  tools and knowledge, and serves every Gizmo surface — Manager, Client, and
  Website — through conversations owned by the server.
- **[Confirmed]** Conversations are shared across Manager, Client, and Website.
  They are server-side conversations, not per-surface silos.
- **[Confirmed]** Prefer existing mechanisms: integration metadata, capability
  interfaces, discovery, options, and dependency injection.
- **[Confirmed]** Gizmo.AI ships as a standalone, in-process module — a built-in
  submodule of the server — not a separate process or listener. Third-party
  compatible integrations follow later and implement the same capability
  interfaces.
- **[Proposal]** Capability contracts (interfaces, shared AI types) stay in the
  server's shared extensibility surface, so the built-in module and future
  third-party integrations implement identical contracts. This states a boundary,
  not a Stage 4 repository assignment.

## 2. Conversations

- **[Confirmed]** The conversation system supports these kinds:
  - operator ↔ AI;
  - operator ↔ user, initiated by either side;
  - user ↔ AI;
  - operator/user ↔ support.
- **[Confirmed]** The server owns conversations; clients participate but do not
  own conversation state.
- **[Implemented]** Proof-of-concept (server repository, AI POC plugin,
  user-tested): operator ↔ AI chat sessions with a DeepSeek participant,
  including a tool call, exercised from an experimental Manager panel. Reply and
  tool success are user-reported; independently re-verified only for connection
  listing, session lifecycle, ownership, and denial behavior on earlier builds.
- **[Implemented]** No implementation exists for operator ↔ user, user ↔ AI, or
  support conversations, and no shared conversation store exists.
- **[Implemented]** The declared AI chat contract already models multi-participant
  history: a turn's history carries the AI's own messages as assistant messages and
  messages of people, other AIs, and the support side as user messages with an
  author label.
- **[Proposal]** AI is a participant type on server-owned conversations rather
  than a separate chat product: some conversation kinds include an AI participant
  (operator ↔ AI, user ↔ AI), others only people (operator ↔ user, support).
  Conversation state must not depend on which connection or model serves a turn.
- **[Open]** Whether an AI participant may be added to operator ↔ user and support
  conversations, or only to dedicated AI conversations.
- **[Open]** Initiation rules for support conversations (which side may open one).

## 3. Sessions, routing, and delivery

- **[Confirmed]** The server owns sessions, routing, authentication, and
  communication with the destination (Manager, Client, or Website).
- **[Implemented]** POC sessions (operator ↔ AI only): held in process memory,
  bound to the owning operator, opaque server-issued identifiers, bounded
  lifetime (30 minutes) and count (8 per operator, 256 total), 8 KiB per-message
  bound, admission and ownership re-checked on every request, lost on restart.
- **[Proposal]** Session semantics are defined once, server-side, and reused by
  every conversation kind and surface; clients never become session owners.
- **[Open]** Session semantics for the shared conversation system (lifetime,
  bounds, identity of participants other than operators).
- **[Open]** Routing rules between surfaces and participants, and how messages
  reach each destination (delivery mechanism per surface).
- **[Open]** Persistence of conversations and sessions (today in-memory only).
- **[Open]** Transport and DTOs between server and clients.

## 4. AI model connections

- **[Confirmed]** One provider implementation per LLM; DeepSeek is first.
- **[Confirmed]** Model discovery timing and per-surface model selection in the UI
  are open and must not be assumed.
- **[Implemented]** Declared chat-model contract (`IAIChatModelProvider`):
  a connection lists its models (`GetModelsAsync`) and produces one AI turn
  (`ProcessAsync`) from model id, bounded history, instructions, and the caller's
  tool invoker. Multiple connections of one provider type are supported by the
  contract — one integration instance per connection, each with its own settings.
  Outcomes are reported as stable statuses (succeeded, failed, unauthorized,
  rate-limited, model not found, context too long, refused, unavailable) with
  token usage preserved.
- **[Implemented]** Built-in DeepSeek provider (local extraction, **not yet built
  or runtime-verified**): OpenAI-compatible Chat Completions endpoint; per
  connection options — provider id, API key, comma-separated model ids (validated:
  unique, non-empty); requests for unconfigured models are refused; SDK retries
  disabled — retry policy belongs to the host; failures map to the stable statuses
  above; logs carry no key, endpoint, or provider message. No tools advertised yet.
- **[Implemented]** The built-in module intentionally reuses the earlier POC
  plugin's module identity so existing integration rows keep working; the built-in
  module and the old experimental plugin must never be deployed together.
- **[Implemented]** POC: provider called server-side only; the browser never
  contacts the model provider; replies non-streaming.
- **[Open]** When models are discovered (at configuration time, per request, or
  cached) and how each surface presents model selection.
- **[Open]** Host-level retry, timeout, and streaming policy.
- **[Open]** Whether and how models advertise tool capability once tools ship.
- **[Open]** Whether AI invocation is centralized in the host or performed inside
  the provider module — the contract permits either; no host-centralized
  invocation is verified today.

## 5. AI tools

- **[Confirmed]** Tools are discovered via reflection against explicit attribute
  declarations and are available independently of the model provider.
- **[Confirmed]** The first candidate tool is
  `get_current_operator_branches` — returns the branches the current operator may
  access, takes no arguments. Candidate status means the final tool set is not
  frozen.
- **[Confirmed]** Tool authorization follows the metadata model in §8: explicit
  `[Authorize]` or `[AllowAnonymous]` per tool; a tool without authorization
  metadata is hidden — not listed, not invocable.
- **[Implemented]** Declared tool contracts:
  - `IAIToolProvider` — marks the module class whose attributed methods are tools;
  - `AIToolAttribute` — tool name (bounded length, integration-suffixed), English
    model-facing description, read-only hint;
  - `IAIToolInvoker` — host-implemented, bound to the current caller and turn;
    exposes only the tools the caller may use, re-checks authorization at each
    invocation, enforces a per-turn tool-call cap, and records every call and
    result;
  - `IAICallerAccessor` — supplies the current caller to tools and knowledge
    sources; `null` outside a tool call or AI turn.
- **[Implemented]** POC tool: `get_current_operator_branches`, read-only, one
  shared executor behind two thin adapters (internal chat path, in-process MCP
  path); executed by re-entering the server's own authorized branches endpoint
  over loopback HTTPS with the invocation's operator identity; a call with no
  validated caller is denied before any work. Registration in the POC is manual;
  reflection-based catalog discovery is **not yet implemented**.
- **[Confirmed]** The loopback re-entry path must not be removed before an
  alternative with equivalent guarantees exists.
- **[Proposal]** One host-owned tool catalog aggregates every provider's
  attributed methods, filtered by metadata completeness and authorization; the
  same catalog serves built-in conversations now and MCP later, through the same
  invoker.
- **[Open]** Where the first tool and future tools live (module, server host, or
  separate integrations); the full tool set; the per-turn call cap value; catalog
  refresh behavior after restarts or configuration changes.

## 6. Knowledge sources

- **[Confirmed]** Knowledge is a contract only at this stage; no implementation is
  in scope.
- **[Implemented]** Declared knowledge contract (`IAIKnowledgeSource`): search
  (query text, result limit, branch) and fetch one article (id, branch). Both
  methods filter by branch and by the caller's roles, so a model-supplied article
  id cannot reach another branch's or audience's content; a failing source is
  skipped by the host.
- **[Open]** Which knowledge sources exist first, and whether the built-in module
  provides one.

## 7. MCP exposure (deferred)

- **[Confirmed]** MCP is optional and later; it would expose the same tool catalog
  through the same invoker. MCP authentication is unsettled; there is no public
  MCP endpoint now and none may be assumed.
- **[Implemented]** POC exercised only an in-process MCP adapter for the single
  tool; no MCP route, listener, or credential exchange was mapped in the host.

## 8. Identity, authentication, and authorization

- **[Confirmed]** The caller is a trusted caller: identity is derived by the
  server. The model cannot override caller identity, cannot receive credentials or
  secrets, and cannot trigger a privileged bypass of existing authorization.
- **[Confirmed]** No state leaks across requests between callers.
- **[Confirmed]** Every AI-reachable endpoint and tool declares authorization
  explicitly — `[Authorize]` or `[AllowAnonymous]`. No metadata means hidden.
- **[Confirmed]** The catalog filters items, and authorization is re-checked
  immediately before invocation; denial happens before the method executes.
- **[Confirmed]** Authentication, tool authorization, and resource authorization
  are separate concerns and must stay separate.
- **[Implemented]** POC: existing operator JWT bearer authentication; API-key and
  basic callers are not admitted as operators; module controllers declare their own
  authorization (the host defines no fallback policy); unknown and foreign
  sessions return identical errors with no data disclosure; a caller-supplied
  operator id never becomes a tool argument. The POC's error mapping is
  provisional and not yet approved by the shared contract owner.
- **[Implemented]** Provider API keys are stored as plaintext in the integration
  configuration (accepted for the local POC only; forms mask input, storage does
  not encrypt). Keys never enter chat bodies, model-facing content, or logs.
- **[Open]** Authentication and admission for user identities on Client and
  Website (operator admission exists; user-side admission for AI conversations is
  unspecified, including whether website participants need Gizmo accounts).
- **[Open]** Provider key storage for production (secret store or accepted
  plaintext risk).

## 9. Module model and extensibility

- **[Confirmed]** Gizmo.AI is a standalone in-process module, shipped as a
  built-in submodule of the server — no standalone listener or process.
- **[Confirmed]** Third-party compatible integrations are expected eventually and
  implement the same capability interfaces as the built-in module.
- **[Implemented]** A built-in module registration path exists (bot and SMS
  assemblies, plus selected host types) and uses the same discovery and
  registration logic as plugin DLLs. Modules and integration instances register at
  startup; enabling or adding one requires a server restart; disabling or deleting
  a connection takes effect per request.
- **[Implemented]** One integration row per connection; configuration is read
  through the module context; options are validated with data annotations;
  sensitive values are masked in forms only.
- **[Implemented]** Capability contracts carry display names and capability
  identifiers shown by integration settings ("AI chat", "AI tools", "AI
  knowledge").
- **[Proposal]** First release of the built-in module ships the DeepSeek chat
  connection. Tools and knowledge are contributed independently — by the same
  module, the server host, or other integrations — and keep working with any
  compliant provider.
- **[Open]** Exact repository boundaries: which repository hosts the contracts,
  the built-in module, tools, and shared AI types; whether shared contracts are
  delivered as package, submodule, or both.

## 10. Operational requirements

- **[Confirmed]** No standalone listener or separate process; no sandbox
  requirement; no hot reload. A server restart is an acceptable way to apply
  module and connection changes.
- **[Implemented]** The POC matched this: plugin loaded at startup; connection
  disable effective without restart; in-memory sessions lost on restart
  (accepted for the POC).

## 11. Out of scope of this specification

Roadmap and stage sequencing (Stage 4+), per-repository work assignment,
transport/DTO/storage choices, knowledge implementation, MCP productization,
secret storage, and streaming behavior are outside this document — several appear
in §12 as open decisions rather than scoped work.

## 12. Open decisions

Consolidated for approval; each must be decided before or during Stage 4 planning,
not defaulted silently:

1. AI participant eligibility across conversation kinds; support initiation rules.
2. Session and routing semantics for the shared conversation system; participant
   identity model for users.
3. Persistence of conversations and sessions.
4. Transport, DTOs, and per-surface delivery mechanism.
5. Model discovery timing and per-surface model selection UI.
6. Execution context and host-centralized invocation (current state unverified).
7. Hosting location of the first tool; final initial tool set; catalog refresh.
8. MCP authentication scheme (only when MCP work starts).
9. Knowledge sources (only when knowledge work starts).
10. User-side authentication for Client and Website AI conversations.
11. Provider key storage for production.
12. Client-visible error contract (finalize the provisional POC mapping).
13. Repository boundaries and shared-contract delivery.

## 13. Evidence basis and approval checkpoint

Evidence basis for the **[Implemented]** items: the AI capability contracts and
the built-in DeepSeek provider were read from the local transition working copy;
the POC plugin, its guide, and the spike design notes were read from the server
repository working tree. DeepSeek reply and tool-call success via the Manager
spike are user-reported and were not independently re-executed while drafting.
The built-in provider and its host wiring are not built or runtime-verified. The
public Gizmo.AI repository is currently empty; this file is a local draft and no
approval is claimed or implied.

**Approval checkpoint.** This draft requires explicit user approval of the
**[Confirmed]** statements, the **[Proposal]** items, and disposition of the
**[Open]** decisions before any implementation or publication work proceeds.
