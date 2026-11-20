import sys
from docx import Document
from docx.shared import Pt

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

path = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历.docx"
doc = Document(path)

for i in (23, 24, 25, 26, 31, 32, 33):
    p = doc.paragraphs[i]
    pf = p.paragraph_format
    print(f"[{i}] style={p.style.name!r}")
    print(f"   align={pf.alignment} space_before={pf.space_before} space_after={pf.space_after} line={pf.line_spacing} first_line={pf.first_line_indent} left={pf.left_indent}")
    print(f"   tabs={[(t.position, t.alignment) for t in pf.tab_stops]}")
    print(f"   text={p.text[:50]!r}")

print("\nstyles:", [s.name for s in doc.styles if s.type is not None][:40])