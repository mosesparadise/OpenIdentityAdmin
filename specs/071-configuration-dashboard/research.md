# Decisions

Use a seek over canonical application IDs and a bounded secondary issue query. This avoids offsets and per-row lookups. Retain historical issues for retired records even after schedule cleanup. Reuse the job revision for stale checks. Worker scheduling alone cannot guarantee an interactive result because scheduling defaults to off.
