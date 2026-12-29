"""Small offline evidence records in a private Linux directory outside the checkout."""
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


def read_bytes(path):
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
                and not info.st_mode & 0o077 and 0 < info.st_size <= LIMIT, 'private file')
        data = stream.read(LIMIT + 1)
        require(len(data) == info.st_size, 'changed file')
    return data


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
