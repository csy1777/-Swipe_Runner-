import sys
from docx import Document

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SRC = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历.docx"
doc = Document(SRC)

for i in (24, 25, 28, 29, 32, 33):
    p = doc.paragraphs[i]
    print(f"\n===== [{i}] {p.text[:30]!r} =====")
    print(p._p.xml[:1200])