"""Report only the bounded marker from a disposable local issuer container."""
import re
import subprocess
import time

allowed = re.compile(r"^OIDCONSENTCHECK (?:Form|Authorize) (?:NativeError|(?:Cancellation|Timeout|Persistence|Database|Other) (?:[A-Za-z]+\.[0-9]+\.-?[0-9]+(?:,[A-Za-z]+\.[0-9]+\.-?[0-9]+){0,47})?)$")
seen = set()
while True:
    containers = subprocess.run(["docker", "ps", "--format", "{{.ID}} {{.Names}}"], capture_output=True, text=True)
    for row in containers.stdout.splitlines():
        container, name = row.split(" ", 1)
        if not name.endswith("-auth"):
            continue
        output = subprocess.run(["docker", "logs", "--since", "8s", container], capture_output=True, text=True, errors="replace")
        for line in (output.stdout + output.stderr).splitlines():
            if line not in seen and (allowed.fullmatch(line) or re.fullmatch(r"OIDCHECKTIME (?:Authorize|Form) [0-9]{1,7}", line)):
                print(line, flush=True)
                seen.add(line)
    time.sleep(2)
