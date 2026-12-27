"""Read the text layer only. The desktop app handles missing pages via Windows OCR."""
import base64
import json
import sys
from pypdf import PdfReader

path = base64.b64decode(sys.stdin.readline().strip()).decode("utf-8")
with open(path, "rb") as source:
    book = PdfReader(source, strict=False)
    if book.is_encrypted or len(book.pages) > 500:
        sys.exit(1)
    pages = []
    for page in book.pages:
        try:
            pages.append((page.extract_text() or "").strip()[:4500])
        except Exception:
            pages.append("")
    print(json.dumps(pages, ensure_ascii=False))
