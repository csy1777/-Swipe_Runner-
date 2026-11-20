import sys
import shutil
from datetime import datetime

from docx import Document
from docx.shared import Pt, Emu
from docx.oxml.ns import qn

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SRC = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历.docx"
BACKUP = SRC.replace(".docx", ".备份-" + datetime.now().strftime("%Y%m%d-%H%M%S") + ".docx")

FONT = "宋体"


def set_font(run, size_pt, bold):
    run.font.name = FONT
    run.font.size = Pt(size_pt)
    run.bold = bold
    rpr = run._element.get_or_add_rPr()
    rfonts = rpr.find(qn("w:rFonts"))
    if rfonts is None:
        rfonts = rpr.makeelement(qn("w:rFonts"), {})
        rpr.append(rfonts)
    rfonts.set(qn("w:eastAsia"), FONT)
    rfonts.set(qn("w:ascii"), FONT)
    rfonts.set(qn("w:hAnsi"), FONT)


def style_title(p):
    p.style = doc.styles["Normal"]
    pf = p.paragraph_format
    pf.alignment = 0
    pf.space_before = Pt(0)
    pf.space_after = Pt(0)
    pf.first_line_indent = Emu(459105)


def style_body(p):
    p.style = doc.styles["Normal (Web)"]
    pf = p.paragraph_format
    pf.space_before = Pt(0)
    pf.space_after = Pt(0)
    pf.line_spacing = 1.5


shutil.copy2(SRC, BACKUP)
print("backup:", BACKUP)

doc = Document(SRC)

target = None
for p in doc.paragraphs:
    if p.text.startswith("<<PVZ"):
        target = p
        break

if target is None:
    raise SystemExit("未找到 <<PVZ 段落")

# ---------- 标题行 ----------
title = target.insert_paragraph_before()
style_title(title)

r = title.add_run("<<Swipe Runner 跑酷射击>>")
set_font(r, 12, True)

r = title.add_run("     ")
set_font(r, 11, True)

r = title.add_run(" " * 26)
set_font(r, 10, True)

r = title.add_run("2026年11月-至今")
set_font(r, 10, False)

# ---------- 三条要点 ----------
items = [
    ("1.战斗系统重构：",
     "把投射物里硬编码的爆炸逻辑抽成 IBulletEffect 效果管线，拆分「作用对象（单体/范围）」与「效果（爆炸/燃烧/冰冻）」"
     "两个正交维度，新增效果只需注册即可生效，子弹本体无需改动。"),
    ("2.Roguelite 系统：",
     "基于 Zenject 搭建局内服务层，实现技能解锁（位掩码）、数值加算、芯片经济、随机商店与奖励抽卡（22 张 ScriptableObject 卡牌），"
     "配套价格递增、重抽扣费、重复卡折算等经济规则。"),
    ("3.存档与状态管理：",
     "扩展 PlayerProgress 同时承载永久层与局内层，通过 IProgressSaver / IProgressReader 注册制统一读写 JSON 存档；"
     "实现自动存档与失败重置，并修复读档未完成时自动存档覆盖存档导致的丢档问题。"),
]

for head, body in items:
    p = target.insert_paragraph_before()
    style_body(p)
    r = p.add_run(head)
    set_font(r, 10, True)
    r = p.add_run(body)
    set_font(r, 10, False)

doc.save(SRC)
print("saved:", SRC)