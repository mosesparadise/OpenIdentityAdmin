# Delivery plan

Implement the [ordered tasks](tasks.md) in independent pull requests. For each, obtain narrow architecture and test review and specialist input where relevant, test positive and negative paths, reconcile [verification](verification.md), inspect the actual diff and require a clean GitHub gate. Verify the squash tree before starting the next item.

Use the repository SDK, local private viewer feeds and generated assets. Build only from reviewed committed sources. Stage in private scratch space. Keep publishing and inspection tools outside the runtime. Use Linux with the existing Docker and Python toolchain. Avoid automatic pushes and live operations.

Preserve the production default of dormant access until activation is explicitly configured and independently verified. Keep smoke tests distinct from a complete authenticated stack. Use the existing Aspire tests alongside packaged process and provider rehearsals. Use disposable stores, synthetic data and bounded operations. Keep backup material, credentials and raw logs private. Dispose only owned resources. End recovery exercises in isolation.

Record verification limits and unresolved release gates explicitly. Changes to identity policy, deployment, hosting selection or external declarations are outside this engineering batch.
