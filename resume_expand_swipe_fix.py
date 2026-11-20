import sys
import copy
import shutil
from datetime import datetime

from docx import Document
from docx.text.paragraph import Paragraph
from docx.shared import Pt
from docx.oxml.ns import qn

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SRC = r"C:\Users\19462\OneDrive\Desktop\简历\陈思宇-Unity客户端-简历-新增项目.docx"
BACKUP = SRC.replace(".docx", ".备份2-" + datetime.now().strftime("%Y%m%d-%H%M%S") + ".docx")

FONT = "宋体"

BULLETS = [
    ("1.射击模式与过热系统：",
     "设计并实现单发 / 三连发 / 全自动三种射击模式，统一到「热量」资源循环——开火累积热量、达上限强制过热锁枪、"
     "冷却结束自动恢复；参数全部配置化（连发数、热量、冷却、恢复时间），HUD 实时反馈过热状态。"),

    ("2.元素子弹与效果管线：",
     "实现命中点球形范围爆炸（OverlapSphereNonAlloc 区域查询、距离衰减、目标去重、缓冲复用零 GC）与燃烧 DoT"
     "（目标侧 tick 结算、对象池回收自动清理、规避 DoT 打断状态机导致的死锁）；把子弹内硬编码的效果逻辑抽成 "
     "IBulletEffect 管线，拆分「作用对象（单体/范围）」与「效果（爆炸/燃烧/冰冻）」两个正交维度，新增效果只需注册、"
     "子弹本体不改；冰冻以材质替换 + 动画暂停 + 受击态屏蔽实现，规避状态机卡死。"),

    ("3.稳定性排查：",
     "通过 Windows 事件日志与 Unity minidump 定位 PhysX 运动学更新任务的空指针崩溃，结合崩溃前日志还原触发链路，"
     "产出「死亡表现延迟一帧结算、禁止在物理步内创建/销毁刚体」的规避方案。"),

    ("4.Roguelite 局内构筑：",
     "落地双层进度模型：永久层（金币 / 零件 / 关卡）跨局保留，局内层（芯片 / 技能 / 数值 / 商店价格 / 抽卡记录）"
     "在失败时整体重置并回到第 1 关；实现 22 张 ScriptableObject 卡牌（效果 / 数值 / debuff），商店 9 格按权重抽取，"
     "效果卡以独立 18% 概率插入以控制稀有度；价格按类别递增（数值卡 200+60n、效果卡 600+200n），重抽 100+100n 递增扣费；"
     "免费抽卡按 3 / 5 / 15 关发放，卡池严格隔离、候选按关卡缓存防重抽、领取与过期记录保证一关只发一次；"
     "并以「商店已拥有的效果卡不可再购、重复卡仅在抽卡中折算芯片」堵住刷芯片漏洞。"),

    ("5.存档与状态管理：",
     "扩展 PlayerProgress 同时承载永久层与局内层，通过 IProgressSaver / IProgressReader 注册制统一收集、单 JSON 落盘"
     "保证一致性；用 Zenject NonLazy 解决服务晚于读档构造导致的读档失效；实现失焦 / 退出自动存档，并以「读档完成」"
     "闸门修复自动存档在读档中途把钱包写 0 的丢档问题。"),

    ("6.架构与工具：",
     "抽出 BuffCardService 统一卡牌应用层（是否拥有 / 应用效果 / 重复折算），使商店与抽卡服务互不依赖；UI 视图与业务解耦，"
     "卡槽只负责展示与回调；自研编辑器工具（一键清档、三态调试开关、退出 Play 前存档），并完成一轮死代码清理与依赖注入重构。"),
]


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
print("backup:", BACKUP)

doc = Document(SRC)
paras = doc.paragraphs

start = None
for i, p in enumerate(paras):
    if p.text.startswith("1.射击模式"):
        start = i
        break
if start is None:
    raise SystemExit("未找到射击模式条目")

# 先把 4 条旧要点和"其后那一段"的引用都抓稳，再删，避免索引错位
block = [paras[start + k] for k in range(4)]
anchor = paras[start + 4]._p
template_ppr = copy.deepcopy(paras[start]._p.pPr)

for p in block:
    p._element.getparent().remove(p._element)

for head, body in BULLETS:
    new_p = anchor.makeelement(qn("w:p"), {})
    anchor.addprevious(new_p)

    para = Paragraph(new_p, None)
    if para._p.pPr is not None:
        para._p.replace(para._p.pPr, copy.deepcopy(template_ppr))
    else:
        para._p.insert(0, copy.deepcopy(template_ppr))

    r = para.add_run(head)
    set_font(r, 10, True)
    r = para.add_run(body)
    set_font(r, 10, False)

try:
    doc.save(SRC)
    out = SRC
except PermissionError:
    out = SRC.replace(".docx", "-v2.docx")
    doc.save(out)

print("saved:", out)

# 校验
chk = Document(out)
texts = [p.text for p in chk.paragraphs]
print("has PVZ title:", any(t.startswith("<<PVZ") for t in texts))
print("leftover old bullets:", sum(1 for t in texts if t.startswith(("2.元素子弹系统", "4.局内构筑设计"))))
print("new bullets:", sum(1 for t in texts if t.startswith(("1.射击模式", "2.元素子弹与效果管线", "3.稳定性排查", "4.Roguelite 局内构筑", "5.存档与状态管理", "6.架构与工具"))))