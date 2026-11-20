import sys
from docx import Document
from lxml import etree

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SRC = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历.docx"
doc = Document(SRC)

for i in (24, 25, 28, 29):
    p = doc.paragraphs[i]
    print(f"\n===== [{i}] {p.text[:24]!r} =====")
    ppr = p._p.pPr
    if ppr is None:
        print("  (no pPr)")
        continue
    print(etree.tostring(ppr, pretty_print=True).decode("utf-8"))