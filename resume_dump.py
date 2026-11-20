import sys
from docx import Document

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

path = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历.docx"
doc = Document(path)

print("=== PARAGRAPHS ===")
for i, p in enumerate(doc.paragraphs):
    text = p.text.replace("\n", "\\n")
    print(f"[{i}] style={p.style.name!r} len={len(p.text)} text={text[:160]!r}")

print("\n=== TABLES ===", len(doc.tables))
for ti, t in enumerate(doc.tables):
    print(f"table {ti}: rows={len(t.rows)} cols={len(t.columns)}")
    for ri, row in enumerate(t.rows):
        cells = [c.text.replace("\n", "\\n")[:60] for c in row.cells]
        print(f"  r{ri}: {cells}")

print("\n=== SECTIONS ===")
for s in doc.sections:
    print(f"page={s.page_width}x{s.page_height} margins L/R/T/B={s.left_margin}/{s.right_margin}/{s.top_margin}/{s.bottom_margin}")