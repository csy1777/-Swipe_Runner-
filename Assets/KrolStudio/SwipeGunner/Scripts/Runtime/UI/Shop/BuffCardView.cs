using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KrolStudio
{
    /// <summary>
    /// 一个卡槽（纯展示组件，商店和抽卡共用）。
    ///
    /// 它【不】知道"商店"或"抽卡"的存在：只负责画 标题 / 描述 / 价格 / 按钮文字，
    /// 点一下就把这张卡回调给宿主面板。是花钱买还是免费拿、按钮能不能点，
    /// 全部由 ShopPanel / DrawPanel 决定。
    ///
    /// 这样两边的规则互不渗漏：抽卡面板不需要认识价格和芯片，商店面板也不需要认识免费抽卡。
    /// </summary>
    public class BuffCardView : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI title;
        [SerializeField] Image icon;
        [SerializeField] TextMeshProUGUI description;
        [SerializeField] TextMeshProUGUI price;
        [SerializeField] Button button;
        [SerializeField] TextMeshProUGUI buttonLabel;

        [Header("技能卡配色（效果卡用来和数值卡区分）")]
        [SerializeField] Color effectTitleColor = new Color(0.80f, 0.62f, 1f, 1f);
        [SerializeField] Color effectDescriptionColor = new Color(0.74f, 0.70f, 0.92f, 1f);

        [Header("debuff 配色（有得有失，用暖色警示）")]
        [SerializeField] Color debuffTitleColor = new Color(1f, 0.66f, 0.42f, 1f);
        [SerializeField] Color debuffDescriptionColor = new Color(1f, 0.80f, 0.68f, 1f);

        BuffCardDef card;
        System.Action<BuffCardDef> onClicked;

        Color normalTitleColor;
        Color normalDescriptionColor;

        void Awake()
        {
            if (button != null)
                button.onClick.AddListener(HandleClick);

            // 记下 prefab 里配的"普通卡"颜色，效果卡用另一套，其余卡恢复成这套
            if (title != null) normalTitleColor = title.color;
            if (description != null) normalDescriptionColor = description.color;
        }

        void OnDestroy()
        {
            if (button != null)
                button.onClick.RemoveListener(HandleClick);
        }

        /// <summary>绑定一张卡并显示。</summary>
        /// <param name="def">卡数据</param>
        /// <param name="priceText">价格位置显示什么（商店传价格或"已拥有"，抽卡传"免费"）</param>
        /// <param name="buttonText">按钮文字（"购买" / "兑换 150" / "选择"）</param>
        /// <param name="interactable">按钮能不能点（由面板判断芯片够不够）</param>
        /// <param name="clicked">点击回调（面板决定买还是免费拿）</param>
        public void Bind(BuffCardDef def, string priceText, string buttonText, bool interactable,
                         System.Action<BuffCardDef> clicked)
        {
            card = def;
            onClicked = clicked;

            if (title != null) title.text = def.title;
            if (description != null) description.text = def.description;
            if (price != null) price.text = priceText;
            if (buttonLabel != null) buttonLabel.text = buttonText;
            if (button != null) button.interactable = interactable;

            // 没配图时把 Image 关掉，否则会显示一个白色方块
            if (icon != null)
            {
                icon.sprite = def.icon;
                icon.enabled = def.icon != null;
            }

            // 按卡牌类型换色：效果卡偏紫（解锁技能），debuff 偏橙（有代价），数值卡保持白/灰
            if (title != null || description != null)
            {
                Color titleColor = normalTitleColor;
                Color descriptionColor = normalDescriptionColor;

                switch (def.kind)
                {
                    case BuffCardKind.Effect:
                        titleColor = effectTitleColor;
                        descriptionColor = effectDescriptionColor;
                        break;

                    case BuffCardKind.Debuff:
                        titleColor = debuffTitleColor;
                        descriptionColor = debuffDescriptionColor;
                        break;
                }

                if (title != null) title.color = titleColor;
                if (description != null) description.color = descriptionColor;
            }
        }

        void HandleClick()
        {
            if (card == null)
                return;

            onClicked?.Invoke(card);
        }
    }
}