"""Read one bounded capacity evidence file without echoing its contents."""
from hashlib import sha256
import json

if __package__ == "capacity":
    from product_release import contents, manifest
else:
    from ..product_release import contents, manifest


def read_bytes(path, limit):
    """Read one bounded regular file before any parsing or comparison."""
    size = manifest.regular(path).st_size
    if not 0 < size <= limit:
        raise ValueError("Invalid evidence size")
    with path.open("rb") as stream:
        raw = stream.read(limit + 1)
    if len(raw) != size:
        raise ValueError("Evidence size changed")
    return raw


def decode(text):
    """Reject duplicate properties and nonstandard floating-point literals at any depth."""
    def reject(_):
        raise ValueError("Invalid evidence number")
    return json.loads(text, object_pairs_hook=contents.unique, parse_constant=reject)


def load(path, limit, *, expected_digest=None):
    """Check the same regular-file bytes used for duplicate-free UTF-8 JSON parsing."""
    try:
        raw = read_bytes(path, limit)
        if expected_digest is not None and sha256(raw).hexdigest() != expected_digest:
            raise ValueError
        return decode(raw.decode("utf-8"))
    except (ValueError, RecursionError, OSError):
        raise ValueError("Invalid capacity evidence") from None
