import sys
import copy
import shutil
from datetime import datetime

from docx import Document
from docx.text.paragraph import Paragraph
from docx.shared import Pt
from docx.oxml.ns import qn

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SRC = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历-新增项目-最终.docx"
BACKUP = SRC.replace(".docx", ".备份-" + datetime.now().strftime("%Y%m%d-%H%M%S") + ".docx")

FONT = "宋体"
HEAD = "7.商店与抽卡界面："
BODY = ("用 uGUI + TextMeshPro 搭建商店与抽卡面板（3 个卡槽、翻页、余额、重抽按钮），卡槽支持显示卡牌图标，"
        "并按类型用不同颜色区分技能卡 / 数值卡 / debuff；统一界面字体，并在 HUD 上把芯片和金币并排显示，方便玩家随时对比。")


def set_font(run, size_pt, bold):
    run.font.name = FONT
    run.font.size = Pt(size_pt)
    run.bold = bold
    rpr = run._element.get_or_add_rPr()
    rfonts = rpr.find(qn("w:rFonts"))
    if rfonts is None:
        rfonts = rpr.makeelement(qn("w:rFonts"), {})
        rpr.append(rfonts)
    for attr in ("w:eastAsia", "w:ascii", "w:hAnsi"):
        rfonts.set(qn(attr), FONT)


shutil.copy2(SRC, BACKUP)
doc = Document(SRC)

anchor = None
for p in doc.paragraphs:
    if p.text.startswith("6.架构与工具"):
        anchor = p
        break
if anchor is None:
    raise SystemExit("未找到第 6 条")

template_ppr = copy.deepcopy(anchor._p.pPr)

new_p = anchor._p.makeelement(qn("w:p"), {})
anchor._p.addnext(new_p)

para = Paragraph(new_p, None)
if para._p.pPr is not None:
    para._p.replace(para._p.pPr, copy.deepcopy(template_ppr))
else:
    para._p.insert(0, copy.deepcopy(template_ppr))

r = para.add_run(HEAD)
set_font(r, 10, True)
r = para.add_run(BODY)
set_font(r, 10, False)

try:
    doc.save(SRC)
    out = SRC
except PermissionError:
    out = SRC.replace(".docx", "(2).docx")
    doc.save(out)

print("saved:", out)

chk = Document(out)
for p in chk.paragraphs:
    if p.text[:2] in ("1.", "2.", "3.", "4.", "5.", "6.", "7."):
        print(p.text[:70])