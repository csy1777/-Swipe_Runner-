import sys
import shutil
from datetime import datetime

from docx import Document
from docx.shared import Pt
from docx.oxml.ns import qn

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SRC = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历-新增项目-v2.docx"
BACKUP = SRC.replace(".docx", ".备份-" + datetime.now().strftime("%Y%m%d-%H%M%S") + ".docx")

FONT = "宋体"

REPLACE = {
    "2.元素子弹与效果管线": (
        "2.元素子弹与特效：",
        "实现子弹命中后的范围爆炸（范围内敌人受伤、伤害随距离衰减）与持续燃烧掉血；把原来写死在子弹里的效果拆成独立模块，"
        "爆炸、燃烧、冰冻互不影响，以后加新效果不用改子弹代码；冰冻用替换冰蓝材质 + 暂停动作实现，"
        "并解决了敌人受击动画卡住的问题。",
    ),
    "5.存档与状态管理": (
        "5.存档系统：",
        "把金币、零件等永久数据与技能、商店价格等本局数据统一存进一个存档，退出游戏再进能完整还原；"
        "在切后台、退出时自动保存，并修复了读档尚未完成就自动存档、导致金币和芯片被清零的问题。",
    ),
}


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

hit = 0
for p in doc.paragraphs:
    for prefix, (head, body) in REPLACE.items():
        if p.text.startswith(prefix):
            for r in list(p.runs):
                r._element.getparent().remove(r._element)
            r1 = p.add_run(head)
            set_font(r1, 10, True)
            r2 = p.add_run(body)
            set_font(r2, 10, False)
            hit += 1

if hit != 2:
    raise SystemExit("替换数量异常: " + str(hit))

try:
    doc.save(SRC)
    out = SRC
except PermissionError:
    out = SRC.replace(".docx", "-v3.docx")
    doc.save(out)

print("saved:", out, "replaced:", hit)

# 校验
chk = Document(out)
for p in chk.paragraphs:
    if p.text.startswith(("2.", "5.")) and len(p.text) > 30:
        print("\n" + p.text)