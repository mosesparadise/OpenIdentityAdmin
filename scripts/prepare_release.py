"""Publish and build a candidate locally in an isolated CI workspace."""
import argparse
import json
from pathlib import Path

from product_release import browser, external, images, inspect_images, installation, javascript, managed
from product_release import predecessor, production, publish, runtime, services


def prepare(destination):
    """Pass the independent publication result directly to the image builder."""
    revision, digest = publish.publish(destination)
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
    managed.write(destination.parent / "product-managed.json", inventory)
    managed.write(destination.parent / "product-javascript.json", frontend)
    managed.write(destination.parent / "product-browser.json", resources)
    managed.write(destination.parent / "product-system.json", operating_system)
    managed.write(destination.parent / "product-external.json", dependencies)
    with (destination.parent / "product-images.json").open("x") as report:
        json.dump(receipt, report, sort_keys=True)
        report.write("\n")
    print(f"Built five local images for {revision} with package digest {digest}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    prepare(parser.parse_args().destination)
