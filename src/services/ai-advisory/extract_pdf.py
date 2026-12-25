"""Read a bounded PDF sample in a separate process with no persistent files."""

import io
import json
import sys

from pypdf import PdfReader


def main() -> None:
    reader = PdfReader(io.BytesIO(sys.stdin.buffer.read()), strict=True)
    if reader.is_encrypted:
        return

    if "--pages" in sys.argv or "--item-pages" in sys.argv:
        pages = []
        remaining = 7000
        truncated = False
        for page_number, page in enumerate(reader.pages, start=1):
            if page_number > 12 or remaining <= 0:
                break
            raw_text = page.extract_text() or ""
            if "--item-pages" in sys.argv:
                text = "\n".join(line for raw_line in raw_text.splitlines() if (line := " ".join(raw_line.split())))
            else:
                text = " ".join(raw_text.split())
            if not text:
                continue
            pages.append({"page": page_number, "text": text[:remaining]})
            truncated |= len(text) > remaining
            remaining -= len(pages[-1]["text"])
        result = {"pages": pages, "pageCount": len(reader.pages),
                  "partial": truncated or len(pages) != len(reader.pages)}
        sys.stdout.buffer.write(json.dumps(result, ensure_ascii=False).encode("utf-8"))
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
