import sys
from docx import Document

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

path = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历.docx"
doc = Document(path)

print("=== 项目经历段落全文 ===")
for i, p in enumerate(doc.paragraphs):
    if 23 <= i <= 32:
        print(f"--- [{i}] style={p.style.name} ---")
        print(repr(p.text))
        for r in p.runs:
            print(f"    run: bold={r.bold} size={r.font.size} name={r.font.name} text={r.text[:40]!r}")

print("\n=== 是否已提到相关关键词 ===")
full = "\n".join(p.text for p in doc.paragraphs)
for kw in ["Swipe", "跑酷", "Roguelite", "肉鸽", "弹幕", "射击"]:
    print(kw, kw in full)