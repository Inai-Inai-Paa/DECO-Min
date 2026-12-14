using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MissionOrderSystem : MonoBehaviour
{
    public static MissionOrderSystem Instance { get; private set; }

    [SerializeField] private GameObject _orderPanel;
    [SerializeField] private MIssionPresets mIssion;

    [SerializeField] private GameObject selectIcon;

    [SerializeField] private Button[] buttonObj;

    [SerializeField] private GameObject[] clearIcon;
    [SerializeField] private Animator _titleAnimator;
    [SerializeField] private Animator _panelAnimator;

    [SerializeField] private Image missionTitleImage;

    [SerializeField] private GameObject _buttons;

    // 仮実装
    private int _select = 0;

   private bool _isActive = false;

    private void Awake()
    {
        // シングルトン
        Instance = this;
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

    }
    private void Start()
    {
        _orderPanel.SetActive(false);

        ChangeColor();
        SetButtons(false);
    }

    private void Update()
    {

        //パネルが表示されてなければリターン
        if (!_isActive) return;

        if (!_buttons) return;

        // 決定ボタン = Enter
        if (Keyboard.current != null &&
            Keyboard.current.enterKey.wasPressedThisFrame)
        {
            //   OrderMission();
            if (_select == 0)
            {
                OrderMission();
            }
            else
            {
                OrderPanelClose();

            }

        }

        if (Keyboard.current != null &&
            Keyboard.current.cKey.wasPressedThisFrame)
        {
            // デバッグ用　チェック用 Cキー
            // OrderPanelClose();
        }

        if (Keyboard.current.sKey.wasPressedThisFrame)
        {
            _select++;
            _select %= 2;
            SelectButton();
        }
        if (Keyboard.current.wKey.wasPressedThisFrame)
        {
            _select--;
            _select *= -1;
            SelectButton();
        }
        
    }

    public void OrderMission()
    {
        Debug.Log("OrderMission");
        // ミッション受注
        Missionmanager.Instance.SetMissionStartFlg(true);
        MissionUIManager.Instance.SetMissionRoot(true);
        MissionUIManager.Instance.UpdateUILine();

        OrderPanelClose();
    }

    public void OrderPanelClose()
    {
        Debug.Log("OrderPanelClose");
        // パネルを閉じるアニメーションはここ
        _orderPanel.SetActive(false);
        _isActive = false;
    }

    public void OrderPanelOpen()
    {
        Debug.Log("OrderPanelOpen");
        // パネルを開くアニメーションはここで

        _orderPanel.SetActive(true);
        _isActive = true;

        PlayPanelEffect();
//        PlayTitleEffect();

        _select = 0;
        SelectButton();
        for (int i = 0; i < mIssion.missions.Count; i++)
        {
            if (mIssion.missions[i].isClear)
            {
                clearIcon[i].SetActive(true);
            }
            else
            {
                clearIcon[i].SetActive(false);
            }
        }
    }

    // ボタン決定処理
    private void SelectButton()
    {
        selectIcon.transform.position = buttonObj[_select].transform.position;
        buttonObj[_select].Select();
    }


    // アニメーション再生
    public void PlayTitleEffect()
    {
        // 「カニを倒そう」
        _titleAnimator.Play("UITitleAnime", 0, 0);
    }
    public void PlayPanelEffect()
    {
        // 背景込みでミッション本
        _panelAnimator.Play("UIPanelAnime", 0, 0);
    }
    private void ChangeColor()
    {
        // 初期透明用
        missionTitleImage.color = new Color(1, 1, 1, 0);
        Debug.Log("changecolor");
    }

    public void SetButtons(bool flg)
    {
        _buttons.SetActive(flg);
    }
}
