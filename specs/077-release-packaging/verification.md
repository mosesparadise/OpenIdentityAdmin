# Release packaging evidence

[Task register](tasks.md) · [Delivery plan](plan.md) · [Reproduction](quickstart.md)

The checks below concern engineering candidates in isolation. No deployment, live identity activation, fleet availability, external assessment or production recovery objective is claimed.

- T001 · FR-16–18, NFR-08/14. Architecture review identified ignored files entering embedded resources through wildcards. Test review identified concurrent replacement and partial output risks. Build from an isolated tracked snapshot and promote all roles with no replacement. The quickstart procedure successfully published all five roles from 2a2d84f2 with SDK 10.0.405 and Python 3.12.14, including viewer attribution. Seven publication tests, eight CI scope tests and ten native image preparation controls passed locally. CI runs the publication outside the evidence upload directory. This step exercises packaging without launching services.

- T002 · FR-17/18, NFR-01/02/08/14. Architecture and test review informed checks of active dependency edges, the Unix SQL runtime file, installer-only migration assemblies, closed configuration sections, duplicate JSON properties and symlink rejection. All five real outputs from T001 passed inspection. Seven publisher, six contents and eight CI scope cases passed locally, including damaged copies. The full workflow republishes from the checked commit. The prior T001 run timed out waiting for a callback and lost a sample job. All six local storage cases across three runs passed and full CI passed on attempt 2. The intermittent causes remain unresolved.
