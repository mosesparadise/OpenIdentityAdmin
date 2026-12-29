"""Shared checks for reviewed component evidence and delivered viewer notice bytes."""
import hashlib


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def reviewed_file(directory, binding):
    path = (directory / binding['path']).resolve()
    if not path.is_relative_to(directory.resolve()) or digest(path) != binding['sha256']:
        raise ValueError('Selected renderer evidence differs from its review')
    return path


def require_notices(manifest, bundle, required):
    with_notices = set()
    sections = {}
    for item in manifest['packageRecords']:
        key = (item['type'], item['name'], item['version'])
        if key in with_notices or not item['sections']:
            raise ValueError('Duplicate or missing selected package notice sections')
        with_notices.add(key)
        for section in item['sections']:
            sha, length = section['sectionSha256'], section['sectionBytes']
            if type(length) is not int or length <= 0 or sections.setdefault(sha, length) != length:
                raise ValueError('Invalid selected notice section length')
    if required != with_notices or len(sections) != manifest['uniqueNoticeSections']:
        raise ValueError('Notice inventory differs from the delivered renderer components')
    for sha, length in sections.items():
        marker = b'Section SHA256 ' + sha.encode('ascii') + b'\n' + b'=' * 72 + b'\n'
        offset = bundle.find(marker) + len(marker)
        source = bundle[offset:offset + length]
        if bundle.count(marker) != 1 or len(source) != length or hashlib.sha256(source).hexdigest() != sha:
            raise ValueError('Delivered notice section text differs from the reviewed bytes')
