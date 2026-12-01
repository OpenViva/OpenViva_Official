using System.Collections;
using TMPro;
using UnityEngine;

public class PlotCanvas : MonoBehaviour
{
    [SerializeField] private GameObject _root;

    [Header("Unpurchased State")]
    [SerializeField] private TextMeshProUGUI _purchaseText;
    [SerializeField] private TextMeshProUGUI _priceText;
    [SerializeField] private GameObject _unpurchasedKeybindHint;
    [SerializeField] private GameObject _noFundsText;

    [Header("Purchased State")]
    [SerializeField] private GameObject _purchasedStaticObjects;
    [SerializeField] private RectTransform _fruitSprite;
    [SerializeField] private TextMeshProUGUI _seedText;
    [SerializeField] private GameObject _noSeedsText;

    [Header("Growing State")]
    [SerializeField] private GameObject _growingStaticObjects;

    [Header("Waiting State")]
    [SerializeField] private GameObject _waitingStaticObjects;

    private FarmPlot _parentPlot;
    private float _messageDuration = 2f;
    private bool _purchaseFailed = false;
    private bool _plantingFailed = false;

    private void OnEnable()
    {
        if (_parentPlot != null) AddListeners();
    }

    private void Start()
    {
        _parentPlot = GetComponentInParent<FarmPlot>();
        AddListeners();
    }

    private void AddListeners()
    {
        _parentPlot.OnStateChanged += EnterState;
        _parentPlot.OnPurchaseFailed += PurchaseFailed;
        _parentPlot.OnInRangeChanged += value => SetActive(value);
        _parentPlot.OnSeedSelectionChanged += value => MoveFruitImage(value);
        _parentPlot.OnPlantingFailed += PlantingFailed;
    }

    private void SetActive(bool setActive)
    {
        _root.SetActive(setActive);
    }

    private void EnterState()
    {
        switch (_parentPlot.CurrentState)
        {
            case PlotData.PlotStates.Unpurchased: EnterUnpurchasedState(); break;
            case PlotData.PlotStates.Purchased: EnterPurchasedState(); break;
            case PlotData.PlotStates.Growing: EnterGrowingState(); break;
            case PlotData.PlotStates.Waiting: EnterWaitingState(); break;
            default: break;
        }
    }

    private void EnterUnpurchasedState()
    {
        _purchaseText.gameObject.SetActive(true);
        _priceText.gameObject.SetActive(true);
        _unpurchasedKeybindHint.SetActive(true);

        _purchaseText.SetText($"Purchase '{_parentPlot.Name}'?");
        _priceText.SetText($"{_parentPlot.Price} Taill");
    }

    private void EnterPurchasedState()
    {
        _purchaseText.gameObject.SetActive(false);
        _priceText.gameObject.SetActive(false);
        _unpurchasedKeybindHint.SetActive(false);

        _purchasedStaticObjects.SetActive(true);
        _fruitSprite.gameObject.SetActive(true);
        _seedText.gameObject.SetActive(true);
        _fruitSprite.anchoredPosition = Vector2.right * 25;
        SetSeedsHeld();
    }

    private void PurchaseFailed()
    {
        StartCoroutine(PurchaseFailedCoroutine());
    }

    private IEnumerator PurchaseFailedCoroutine()
    {
        if (_purchaseFailed) yield break;

        _purchaseFailed = true;
        _noFundsText.SetActive(true);
        yield return new WaitForSeconds(_messageDuration);
        _noFundsText.SetActive(false);
        _purchaseFailed = false;
    }

    private void MoveFruitImage(bool moveRight)
    {
        _fruitSprite.anchoredPosition += Vector2.right * (moveRight ? -25 : 25);
        SetSeedsHeld();
    }

    private void SetSeedsHeld()
    {
        int seedsHeld = _parentPlot.CurrentCrop switch
        {
            PlotData.CropTypes.Wheat => FarmManager.Instance.WheatSeeds,
            PlotData.CropTypes.Second => FarmManager.Instance.SecondSeeds,
            PlotData.CropTypes.Third => FarmManager.Instance.ThirdSeeds,
            _ => 0
        };

        _seedText.SetText(seedsHeld.ToString());
        if (seedsHeld < _parentPlot.Yield / FarmManager.Instance.CropsPerSeed) _seedText.color = Color.red;
        else _seedText.color = Color.white;
    }

    private void PlantingFailed()
    {
        StartCoroutine(PlantingFailedCoroutine());
    }

    private IEnumerator PlantingFailedCoroutine()
    {
        if (_plantingFailed) yield break;

        _plantingFailed = true;
        _noSeedsText.SetActive(true);
        yield return new WaitForSeconds(_messageDuration);
        _noSeedsText.SetActive(false);
        _plantingFailed = false;
    }

    private void EnterGrowingState()
    {
        _purchasedStaticObjects.SetActive(false);
        _fruitSprite.gameObject.SetActive(false);
        _seedText.gameObject.SetActive(false);

        _growingStaticObjects.SetActive(true);
    }

    private void EnterWaitingState()
    {
        _growingStaticObjects.SetActive(false);

        _waitingStaticObjects.SetActive(true);
    }

    private void RemoveListeners()
    {
        _parentPlot.OnStateChanged -= EnterState;
        _parentPlot.OnPurchaseFailed -= PurchaseFailed;
        _parentPlot.OnInRangeChanged -= value => SetActive(value);
    }

    private void OnDisable()
    {
        RemoveListeners();
    }
}
