"""Read one bounded capacity evidence file without echoing its contents."""
from hashlib import sha256
import json

if __package__ == "capacity":
    from product_release import contents, manifest
else:
    from ..product_release import contents, manifest


def load(path, limit, *, expected_digest=None):
    """Check the same regular-file bytes used for duplicate-free UTF-8 JSON parsing."""
    try:
        size = manifest.regular(path).st_size
        if not 0 < size <= limit:
            raise ValueError
        with path.open("rb") as stream:
            raw = stream.read(limit + 1)
        if len(raw) != size or expected_digest is not None and sha256(raw).hexdigest() != expected_digest:
            raise ValueError
        return json.loads(raw.decode("utf-8"), object_pairs_hook=contents.unique)
    except (ValueError, RecursionError, OSError):
        raise ValueError("Invalid capacity evidence") from None
