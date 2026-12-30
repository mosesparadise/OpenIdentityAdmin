"""Publish and build a candidate locally in an isolated CI workspace."""
import argparse
from pathlib import Path

from product_release import browser, external, images, inspect_images, installation, javascript, licenses, managed
from product_release import predecessor, production, provenance, publish, runtime, sbom, services


def prepare(destination):
    """Pass the independent publication result directly to the image builder."""
    source, builder = provenance.start()
    revision, digest = publish.publish(destination)
    managed.contents.require(source == revision)
    inventory = managed.inventory(destination, revision, digest)
    frontend = javascript.inventory(revision)
    resources = browser.inventory(destination, inventory)
    dependencies = external.inventory(revision, digest)
    receipt = images.build(destination, revision, digest)
    operating_system = inspect_images.verify(destination, revision, digest, receipt)
    runtime.rehearse(receipt)
    production.rehearse(receipt)
    services.rehearse(receipt)
    installation.rehearse(destination, revision, digest)
    predecessor.rehearse(destination, revision, digest)
    reports = dict(managed=inventory, javascript=frontend, browser=resources, system=operating_system,
                   external=dependencies, images=receipt)
    reports['licenses'] = licenses.inventory(reports)
    document = sbom.build(reports)
    for name, data in reports.items():
        managed.write(destination.parent / f"product-{name}.json", data)
    bill = destination.parent / provenance.BILL
    managed.write(bill, document)
    sbom.verify(managed.contents.read(bill), reports)
    statement = provenance.create(destination, revision, digest, reports, document, builder)
    print(f"Built five local images for {revision} with package digest {digest}")
    return revision, digest, statement


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    _, _, statement_sha256 = prepare(parser.parse_args().destination)
    print(f"Provenance SHA-256 {statement_sha256}")
