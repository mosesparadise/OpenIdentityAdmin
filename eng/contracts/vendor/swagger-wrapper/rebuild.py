#!/usr/bin/env python3
"""Rebuild the private wrapper from pinned source and independently rebuilt JavaScript."""
import argparse
import gzip
import hashlib
import io
import json
from pathlib import Path
import re
import shutil
import subprocess
import tarfile
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
PACKAGE = 'IdentityPlatform.Vendor.SwaggerUI.11.0.1-identityplatform.2.nupkg'
SDK = '10.0.404'
DIST_SHA = '8e7286de0230e431fc8a5a75490d28117af3d0c306413b6f9e17f7bb55045fb6'
BUNDLE_SHA = '6a1b918ed848569cff59d6544a0678210303433067143067c6ead2bb9b0055de'
BUNDLE_LICENSE_SHA = '06bb831f20dcf85ed16d5667537e88099fcd73a0091c25ed1654e31d9145a797'


def verified(data, digest, name):
    if hashlib.sha256(data).hexdigest() != digest:
        raise ValueError(f'Unexpected SHA-256 for {name}')
    return data


def stage_wrapper(archive, dest):
    sources = json.loads((HERE / 'sources.json').read_text())
    with tarfile.open(archive) as tar:
        members = {m.name.partition('/')[2]: m for m in tar if m.isfile()}
        for source in sources:
            name, digest = source['path'], source['sha256']
            filename = Path(name).name
            data = tar.extractfile(members[name]).read()
            if not filename.endswith('.snk'):
                data = data.replace(b'\r\n', b'\n')
            verified(data, digest, name)
            if filename in ('index.js', 'index.html'):
                data = data.replace(b'\n', b'\r\n')
            path = dest / ('notices/Swashbuckle-LICENSE.txt' if name == 'LICENSE' else filename)
            path.write_bytes(data)


def compressed(data):
    blob = io.BytesIO()
    with gzip.GzipFile(fileobj=blob, filename='', mode='wb', mtime=0, compresslevel=9) as stream:
        stream.write(data)
    return blob.getvalue()


def stage_viewer(dist, bundle, dest):
    verified(dist.read_bytes(), DIST_SHA, dist)
    with tarfile.open(dist) as tar:
        css = tar.extractfile('package/swagger-ui.css').read()
        # Upstream Swashbuckle postinstall removes the source map directive.
        css = re.sub(rb'# sourceMappingURL=(.+?\.map)', b'', css)
        (dest / 'swagger-ui.css.gz').write_bytes(compressed(css))
        for filename in ('LICENSE', 'NOTICE'):
            (dest / 'notices' / f'SwaggerUI-{filename}.txt').write_bytes(tar.extractfile('package/' + filename).read())
    data = verified(bundle.read_bytes(), BUNDLE_SHA, bundle)
    (dest / 'swagger-ui-bundle.js.gz').write_bytes(compressed(data))
    license_path = bundle.with_name(bundle.name + '.LICENSE.txt')
    (dest / 'notices' / license_path.name).write_bytes(verified(license_path.read_bytes(), BUNDLE_LICENSE_SHA, license_path))


def normalize_package(source, destination):
    # SDK pack timestamps the ZIP entries. Preserve their exact contents and
    # normalize only the archive envelope so independent builds compare byte-for-byte.
    with zipfile.ZipFile(source) as packed, zipfile.ZipFile(destination, 'w') as stable:
        for name in sorted(packed.namelist()):
            # Give each revision a distinct fixed timestamp. MSBuild skips a DLL
            # when its size and timestamp match the previous output.
            info = zipfile.ZipInfo(name, date_time=(1980, 1, 2, 0, 0, 0))
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            stable.writestr(info, packed.read(name))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', required=True, type=Path, help='pinned Swashbuckle Git source tarball')
    parser.add_argument('--dist', required=True, type=Path, help='swagger-ui-dist 5.34.1 npm tarball')
    parser.add_argument('--bundle', required=True, type=Path, help='rebuilt bundle with adjacent .LICENSE.txt')
    parser.add_argument('--dotnet', default='dotnet')
    parser.add_argument('--output', type=Path, help='write rebuilt package to a directory (default: compare with feed)')
    args = parser.parse_args()
    with tempfile.TemporaryDirectory() as scratch:
        dest = Path(scratch)
        (dest / 'notices').mkdir()
        stage_wrapper(args.source, dest)
        stage_viewer(args.dist, args.bundle, dest)
        shutil.copyfile(HERE / 'Wrapper.csproj.in', dest / 'Wrapper.csproj')
        shutil.copyfile(HERE / 'PACKAGE.md', dest / 'README.md')
        (dest / 'global.json').write_text(json.dumps({'sdk': {'version': SDK, 'rollForward': 'disable'}}))
        # ASP.NET Core and the compiler come with the SDK. No remote restore is needed.
        (dest / 'NuGet.Config').write_text('<configuration><packageSources><clear /></packageSources></configuration>')
        subprocess.run([args.dotnet, 'pack', 'Wrapper.csproj', '-c', 'Release', '-o', 'out'], check=True, cwd=dest)
        rebuilt = dest / PACKAGE
        normalize_package(dest / 'out' / PACKAGE, rebuilt)
        if args.output:
            args.output.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(rebuilt, args.output / PACKAGE)
        elif rebuilt.read_bytes() != (HERE / 'feed' / PACKAGE).read_bytes():
            raise ValueError('Rebuilt wrapper differs from the checked-in package')
        print(f'{hashlib.sha256(rebuilt.read_bytes()).hexdigest()}  {PACKAGE}')


if __name__ == '__main__':
    main()
