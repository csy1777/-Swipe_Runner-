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
        [SerializeField] TextMeshProUGUI description;
        [SerializeField] TextMeshProUGUI price;
        [SerializeField] Button button;
        [SerializeField] TextMeshProUGUI buttonLabel;

        BuffCardDef card;
        System.Action<BuffCardDef> onClicked;

        void Awake()
        {
            if (button != null)
                button.onClick.AddListener(HandleClick);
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
        }

        void HandleClick()
        {
            if (card == null)
                return;

            onClicked?.Invoke(card);
        }
    }
}