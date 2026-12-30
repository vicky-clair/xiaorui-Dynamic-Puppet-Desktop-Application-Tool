# Phase 6 — Development Roadmap (`v1.1+`)

```mermaid
flowchart LR
    V10["v1.0 Baseline<br/>(Current — Shipped)"]
    M0["M0: Data Safety &<br/>Single-Instance<br/>(ARCH-001/002/003/008)"]
    M1["M1: Shell Resilience &<br/>Observability<br/>(ARCH-004/005/006/007)"]
    M2["M2: Compatibility &<br/>Release Polish<br/>(ARCH-009/011)"]
    OPT["Optional / v1.2<br/>(REQ-101..104:<br/>PE Icon, RegisterHotKey,<br/>Auto-Start, Code Sign)"]

    V10 --> M0 --> M1 --> M2 --> OPT
```

## Sequencing Rationale
1. **`M0` First**: Eliminates the two remaining Critical architectural risks (`ARCH-001` multi-instance collision and `ARCH-002` GPU-independent crash recovery) before wider user distribution.
2. **`M1` Second**: Hardens long-running sessions against Windows Shell restarts, laptop dock/undock DPI shifts, and adds field diagnostics (`user://logs/`).
3. **`M2` Third**: Maximizes compatibility with third-party desktop organizers / strict AV suites and completes MIT redistribution notices (`THIRD_PARTY_NOTICES.txt`).
4. **`Optional`**: Executed only after explicit user approval of `OQ-001` ~ `OQ-005`.
