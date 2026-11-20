import sys
from docx import Document

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SRC = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历.docx"
doc = Document(SRC)

start = None
for i, p in enumerate(doc.paragraphs):
    if p.text.startswith("<<Swipe Runner"):
        start = i
        break

print("new block starts at", start)
for i in range(start, start + 6):
    p = doc.paragraphs[i]
    print(f"\n[{i}] style={p.style.name} text={p.text!r}")
    for r in p.runs:
        print(f"    run bold={r.bold} size={r.font.size.pt if r.font.size else None} name={r.font.name} text={r.text[:30]!r}")

print("\n--- 后续 PVZ 是否完整 ---")
for i in range(start + 4, start + 6):
    print(i, doc.paragraphs[i].text[:60])

print("\n项目经历标题位置:", [i for i, p in enumerate(doc.paragraphs) if p.text.strip() == "项⽬经历"])