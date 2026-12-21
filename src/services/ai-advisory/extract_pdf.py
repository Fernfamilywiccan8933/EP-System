"""Read a bounded PDF sample in a separate process with no persistent files."""

import io
import sys

from pypdf import PdfReader


def main() -> None:
    reader = PdfReader(io.BytesIO(sys.stdin.buffer.read()), strict=True)
    if reader.is_encrypted:
        return

    remaining = 6000
    excerpts = []
    for index, page in enumerate(reader.pages):
        if index == 5 or remaining <= 0:
            break
        text = (page.extract_text() or "").strip()
        excerpts.append(text[:remaining])
        remaining -= len(text)
    sys.stdout.buffer.write("\n".join(excerpts).encode("utf-8"))


if __name__ == "__main__":
    main()
