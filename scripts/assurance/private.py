"""Small offline evidence records in a private Linux directory outside the checkout."""
from contextlib import contextmanager
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import sys
from xml.etree.ElementTree import ParseError

from .reviews import register, require

LIMIT = 1 << 20
ERRORS = (ParseError, ValueError, TypeError, OSError, RuntimeError, LookupError, OverflowError)


def exact(value, fields):
    require(isinstance(value, dict) and value.keys() == set(fields.split()), 'evidence schema')


def identity(value):
    require(isinstance(value, str) and re.fullmatch('[a-z0-9][a-z0-9_.-]{0,95}', value), 'opaque identifier')
    return value


def hexadecimal(value, size=64):
    require(isinstance(value, str) and len(value) == size and re.fullmatch('[a-f0-9]+', value), 'digest')
    return value


def candidate(record, revision, configuration):
    require(record['revision'] == hexadecimal(revision, 40) and
            record['configuration'] == hexadecimal(configuration), 'candidate identity')


def reject_number(_):
    raise ValueError('non-integer number')


@contextmanager
def protected(path, limit):
    path = Path(path).absolute()
    require(path.resolve(strict=True) == path and not path.is_relative_to(register.ROOT), 'private location')
    directory = os.open(path.parent, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW)
    try:
        parent = os.fstat(directory)
        require(parent.st_uid == os.geteuid() and not parent.st_mode & 0o077, 'private directory')
        fd = os.open(path.name, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK, dir_fd=directory)
    finally:
        os.close(directory)
    with os.fdopen(fd, 'rb') as stream:
        info = os.fstat(stream.fileno())
        require(stat.S_ISREG(info.st_mode) and info.st_nlink == 1 and info.st_uid == os.geteuid()
                and not info.st_mode & 0o077 and 0 < info.st_size <= limit, 'private file')
        yield stream
        final = os.fstat(fd)
        require(stream.tell() == info.st_size == final.st_size and final.st_mtime_ns == info.st_mtime_ns
                and final.st_ctime_ns == info.st_ctime_ns, 'changed file')


def read_bytes(path):
    with protected(path, LIMIT) as stream:
        return stream.read(LIMIT + 1)


def digest(path, limit):
    with protected(path, limit) as stream:
        checksum = hashlib.sha256()
        remaining = limit + 1
        while remaining:
            block = stream.read(min(remaining, 65536))
            if not block:
                break
            remaining -= len(block)
            checksum.update(block)
        require(remaining > 0, 'oversized file')
        return checksum.hexdigest()


def decode(data):
    return json.loads(data.decode('utf-8'), object_pairs_hook=register.unique_object,
                      parse_constant=reject_number, parse_float=reject_number)


def read(path):
    return decode(read_bytes(path))


def run(args, evaluate, loader=read):
    try:
        require(len(args) == 3, 'expected path, revision and configuration')
        result = evaluate(loader(args[0]), *args[1:])
        line = json.dumps(result, sort_keys=True)
    except ERRORS:
        print('Invalid or unavailable private evidence.', file=sys.stderr)
        return 1
    print(line)
    return 2 if result['blockers'] else 0


def pinned(path, pins):
    """Decode only the exact bytes covered by a single independently supplied SHA-256."""
    expected, = pins
    data = read_bytes(path)
    require(hashlib.sha256(data).hexdigest() == hexadecimal(expected), 'inventory digest')
    return decode(data)
