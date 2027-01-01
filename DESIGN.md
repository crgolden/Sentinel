---
name: Sentinel
colors:
  background: "light-dark(#f4f5f2, #121411)"
  surface: "light-dark(#ffffff, #1b1e1a)"
  ink: "light-dark(#1b1d1a, #eef0ea)"
  ink-2: "light-dark(#50544d, #c0c4ba)"
  muted: "light-dark(#868a82, #8d9188)"
  rule: "light-dark(#dfe1da, #2d312b)"
  accent: "light-dark(#2f6b4f, #6fb58f)"
  accent-ink: "light-dark(#ffffff, #0f1a14)"
  wait: "light-dark(#b8741a, #e0a14a)"
  done: "light-dark(#2f6b4f, #6fb58f)"
  critical: "light-dark(#b3261e, #f06b63)"
  info: "light-dark(#2a5d8f, #7fb2e6)"
typography:
  body:
    fontFamily: "Public Sans, system-ui, sans-serif"
    fontSize: "15px"
    lineHeight: 1.55
  mono:
    fontFamily: "JetBrains Mono, ui-monospace, monospace"
rounded:
  control: "5px"
---

# Design Documentation

## Overview

A control panel for listeners: a dashboard of tiles, a page per listener with its conversation, status and
artifacts, a chat with Sentinel itself, an approvals queue, a page per agent session, each machine's run queue, and
read-only views of run results, investigations, the board of claims and hand-offs, reports, artifacts and the operator
audit log.

The framework is Tailwind CSS 4. `Sentinel/Styles/app.css` holds the theme tokens and the base rules for plain
elements, and nothing else is authored: every other style is a utility class. The build compiles it to
`wwwroot/app.css`, which git ignores. A class list used more than once is a constant in `Styles`, or a shared component.

A page is usable before it is connected: answering, asking, marking a reply read and marking a commit are ordinary forms,
and only the other controls wait, disabled one by one. A small badge in the corner says the page is connecting or
reconnecting, and appears only when that takes longer than a second. The reader never has to reload: the page connects,
reconnects and reloads by itself, and keeps what was typed. A page that has crashed shows Blazor's error notice with a
reload link, hidden until then.

## Colors

Each token holds its light and dark value, and the reader's system setting picks one. Color carries state and nothing
else.

| Token | Meaning |
|---|---|
| `done` | online, healthy, completed, committed, active |
| `wait` | waiting on the operator; degraded; the card points outside the configured address; a low-risk approval |
| `critical` | offline, unhealthy, failed; a high-risk approval; a button that stops or removes something |
| `info` | the caretaker, whatever its state; a turn in progress; a decision |
| `muted` | not yet checked, interrupted, canceled, quiet; secondary text |
| `accent` | links, the primary button, the focus ring, the operator's own words |

`DisplayMapper` is the only place a state's color is chosen.

## Typography

Public Sans for text and JetBrains Mono for ids, paths, commands and messages. Each page has one `h1`; sections are
`h2` with their count in the heading. What a reader wrote or an agent reported keeps its line breaks. Every time shows
in the reader's own time zone and format, and in UTC until the page is connected.

## Layout

- A top bar: brand, Dashboard, Sentinel chat, Approvals, Sessions, Run queue, Run results, Investigations, Board,
  Reports, Artifacts, Audit log, and **Log out** (a POST with an antiforgery token).
- Every section says under its heading what it is for, and an empty one says so in a dashed box.
- A card has a colored left edge: `wait` while it needs the operator, `done` once settled.
- A session page is one column in the order the operator works: goal, questions for the session, questions waiting on
  the operator, commit messages, then what is settled, folded with its count. The first option of a question is the
  session's recommendation and stands out; one click on any option answers.
- A report fills the window's height in a bordered frame below its findings.
- The dashboard is a responsive grid of listener tiles, the caretaker first, then pinned listeners, then the rest by
  name, with a pending-approvals button above it.
- A listener page is two columns on large screens: the conversation beside status and artifacts.
- Approval cards show the tool, the target, the risk badge, the exact arguments, an optional reason, and Approve and
  Reject buttons.

## Element ids

Every element a test selects carries a durable `id`: `listener-tile-{id}`, `listener-state-{id}`,
`transcript-entry-{guid}`, `approval-{guid}`, `approve-{guid}`, `reject-{guid}`, `chat-input`, `chat-send`,
`chat-cancel`, and so on. Ids are never derived from display text.
