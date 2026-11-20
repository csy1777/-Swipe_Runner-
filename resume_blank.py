import sys
from docx import Document
from lxml import etree

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SRC = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历.docx"
doc = Document(SRC)

# 找项目之间的空段落（PVZ 最后一条之后、3DRPG 标题之前）
for i, p in enumerate(doc.paragraphs):
    if p.text.startswith("<<3DRPG"):
        for j in (i - 1, i - 2):
            q = doc.paragraphs[j]
            print(f"[{j}] style={q.style.name} text={q.text!r}")
            ppr = q._p.pPr
            print(etree.tostring(ppr, pretty_print=True).decode("utf-8") if ppr is not None else "(no pPr)")
        break