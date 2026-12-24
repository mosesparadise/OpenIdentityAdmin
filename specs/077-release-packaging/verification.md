# Release packaging evidence

[Task register](tasks.md) · [Delivery plan](plan.md) · [Reproduction](quickstart.md)

The checks below concern engineering candidates in isolation. No deployment, live identity activation, fleet availability, external assessment or production recovery objective is claimed.

- T001 · FR-16–18, NFR-08/14. Architecture review identified ignored files entering embedded resources through wildcards. Test review identified concurrent replacement and partial output risks. Build from an isolated tracked snapshot and promote all roles with no replacement. The quickstart procedure successfully published all five roles from 2a2d84f2 with SDK 10.0.405 and Python 3.12.14, including viewer attribution. Seven publication tests, eight CI scope tests and ten native image preparation controls passed locally. CI runs the publication outside the evidence upload directory. This step exercises packaging without launching services.
