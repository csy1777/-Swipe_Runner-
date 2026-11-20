import sys
import copy
from docx import Document

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SRC = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历.docx"
doc = Document(SRC)

def find(prefix):
    for i, p in enumerate(doc.paragraphs):
        if p.text.startswith(prefix):
            return i
    raise SystemExit("not found: " + prefix)

i_swipe = find("<<Swipe Runner")
i_pvz = find("<<PVZ")

# 用 PVZ 第一条要点的 pPr 作为模板（pStyle 5 + 1.5 倍行距 + 左缩进 3.6 字符）
template_ppr = copy.deepcopy(doc.paragraphs[i_pvz + 1]._p.pPr)

for idx in range(i_swipe + 1, i_pvz):
    p = doc.paragraphs[idx]._p
    old = p.pPr
    if old is not None:
        p.replace(old, copy.deepcopy(template_ppr))
    else:
        p.insert(0, copy.deepcopy(template_ppr))

# 在两个项目之间补一个空行（照抄 3DRPG 前面的空段格式）
i_3d = find("<<3DRPG")
blank_template = copy.deepcopy(doc.paragraphs[i_3d - 1]._p.pPr)

pvz_para = doc.paragraphs[find("<<PVZ")]
new_blank = pvz_para.insert_paragraph_before()
if new_blank._p.pPr is not None:
    new_blank._p.replace(new_blank._p.pPr, blank_template)
else:
    new_blank._p.insert(0, blank_template)

doc.save(SRC)
print("fixed indentation + blank line")