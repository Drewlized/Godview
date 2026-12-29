# Deterministic fault injection

`p018.faults.FaultInjector` applies seeded mutations to disposable event ledgers and records fault name, seed, parameters, resulting events and any environment signal. Seed mismatch and unsupported faults are rejected.

Implemented mutations: delayed receipt timestamps, dropped events, duplicated events, invalid timestamps, stale context generation and wrong target candidate.

Environment signals: focus change, interruption, application termination, model unavailable, resource pressure and network failure. These currently emit typed signals for adapter-driven tests; they do not actually change OS focus, kill an application, unload a model, saturate hardware or disrupt a real network. Such disruptive injections remain unexecuted and prohibited outside disposable VMs. Six deterministic tests cover repeatability, mutation and signal isolation.
