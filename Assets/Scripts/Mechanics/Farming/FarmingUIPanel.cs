using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FarmingUIPanel : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _plotNumber;
    [SerializeField] private TextMeshProUGUI _plotName;
    [SerializeField] private TextMeshProUGUI _completionValue;
    [SerializeField] private GameObject _completedText;
    [SerializeField] private GameObject _emptyText;
    [SerializeField] private TextMeshProUGUI _priceText;
    [SerializeField] private GameObject _seedsText;
    [SerializeField] private TextMeshProUGUI _seedsValue;
    [SerializeField] private GameObject _yieldText;
    [SerializeField] private TextMeshProUGUI _yieldValue;
    [SerializeField] private Slider _irrigationSlider;
    [SerializeField] private TextMeshProUGUI _irrigationValue;
    [SerializeField] private Slider _conditionSlider;
    [SerializeField] private TextMeshProUGUI _conditionValue;

    private PlotData.PlotStates _currentState = PlotData.PlotStates.Unpurchased;

    public void InitializePanel(int number, string name, int price, int yield)
    {
        _completionValue.gameObject.SetActive(false);
        _irrigationSlider.gameObject.SetActive(false);
        _irrigationValue.gameObject.SetActive(false);
        _conditionSlider.gameObject.SetActive(false);
        _conditionValue.gameObject.SetActive(false);
        _emptyText.SetActive(false);

        _plotNumber.SetText($"#{number}");
        _plotName.SetText(name);
        _priceText.SetText($"{price} Taill");
        _yieldValue.SetText(yield.ToString());
        _seedsValue.SetText((yield / FarmManager.Instance.CROPS_PER_SEED).ToString());

        _conditionSlider.maxValue = yield * 10;

        _currentState = PlotData.PlotStates.None;
    }

    /// <summary>
    /// If you are switching to or are already in the 'Growing' state, use UpdatePanel_Growing() instead.
    /// Use this method when switching to a state other than 'Growing'.
    /// </summary>
    /// <param name="state"></param>
    public void UpdatePanel(PlotData.PlotStates state)
    {
        if (state == PlotData.PlotStates.Growing)
        {
            Debug.LogWarning("Please use UpdatePanel_Growing() instead.");
            return;
        }

        if (state == _currentState) return;

        switch (_currentState)
        {
            case PlotData.PlotStates.Unpurchased:
                _priceText.gameObject.SetActive(false);
                _seedsText.SetActive(false);
                _seedsValue.gameObject.SetActive(false);
                _yieldText.SetActive(false);
                _yieldValue.gameObject.SetActive(false);
                break;

            case PlotData.PlotStates.Purchased:
                _emptyText.gameObject.SetActive(false);
                _seedsText.SetActive(false);
                _seedsValue.gameObject.SetActive(false);
                _yieldText.SetActive(false);
                _yieldValue.gameObject.SetActive(false);
                break;

            case PlotData.PlotStates.Growing:
                _completionValue.gameObject.SetActive(false);
                _irrigationSlider.gameObject.SetActive(false);
                _irrigationValue.gameObject.SetActive(false);
                _conditionSlider.gameObject.SetActive(false);
                _conditionValue.gameObject.SetActive(false);
                break;

            case PlotData.PlotStates.Waiting:
                _completedText.SetActive(false);
                _irrigationSlider.gameObject.SetActive(false);
                _irrigationValue.gameObject.SetActive(false);
                _conditionSlider.gameObject.SetActive(false);
                _conditionValue.gameObject.SetActive(false);
                break;

            default: break;
        }

        switch (state)
        {
            case PlotData.PlotStates.Unpurchased:
                _priceText.gameObject.SetActive(true);
                _seedsText.SetActive(true);
                _seedsValue.gameObject.SetActive(true);
                _yieldText.SetActive(true);
                _yieldValue.gameObject.SetActive(true);
                break;

            case PlotData.PlotStates.Purchased:
                _emptyText.gameObject.SetActive(true);
                _seedsText.SetActive(true);
                _seedsValue.gameObject.SetActive(true);
                _yieldText.SetActive(true);
                _yieldValue.gameObject.SetActive(true);
                break;

            case PlotData.PlotStates.Waiting:
                _completedText.SetActive(true);
                _irrigationSlider.gameObject.SetActive(true);
                _irrigationValue.gameObject.SetActive(true);
                _conditionSlider.gameObject.SetActive(true);
                _conditionValue.gameObject.SetActive(true);
                break;

            default: break;
        }

        _currentState = state;
    }

    /// <summary>
    /// If you are switching to a state other than 'Growing', use UpdatePanel() instead.
    /// Use this method only while in or switching to the 'Growing' state.
    /// </summary>
    /// <param name="completion"></param>
    /// <param name="irrigation"></param>
    /// <param name="condition"></param>
    public void UpdatePanel_Growing(float completion, float irrigation, float condition)
    {
        if (_currentState != PlotData.PlotStates.Growing)
        {
            switch (_currentState)
            {
                case PlotData.PlotStates.Unpurchased:
                    _priceText.gameObject.SetActive(false);
                    _seedsText.SetActive(false);
                    _seedsValue.gameObject.SetActive(false);
                    _yieldText.SetActive(false);
                    _yieldValue.gameObject.SetActive(false);
                    break;

                case PlotData.PlotStates.Purchased:
                    _emptyText.gameObject.SetActive(false);
                    _seedsText.SetActive(false);
                    _seedsValue.gameObject.SetActive(false);
                    _yieldText.SetActive(false);
                    _yieldValue.gameObject.SetActive(false);
                    break;

                case PlotData.PlotStates.Waiting:
                    _completedText.SetActive(false);
                    _irrigationSlider.gameObject.SetActive(false);
                    _irrigationValue.gameObject.SetActive(false);
                    _conditionSlider.gameObject.SetActive(false);
                    _conditionValue.gameObject.SetActive(false);
                    break;

                default:
                    _priceText.gameObject.SetActive(false);
                    _emptyText.gameObject.SetActive(false);
                    _seedsText.SetActive(false);
                    _seedsValue.gameObject.SetActive(false);
                    _yieldText.SetActive(false);
                    _yieldValue.gameObject.SetActive(false);
                    break;
            }

            _completionValue.gameObject.SetActive(true);
            _irrigationSlider.gameObject.SetActive(true);
            _irrigationValue.gameObject.SetActive(true);
            _conditionSlider.gameObject.SetActive(true);
            _conditionValue.gameObject.SetActive(true);

            _currentState = PlotData.PlotStates.Growing;
        }

        _completionValue.SetText($"{completion:0}%");
        _irrigationSlider.value = irrigation;
        _irrigationValue.SetText($"{irrigation:0}%");
        _conditionSlider.value = condition;
        _conditionValue.SetText($"{condition:0}");
    }
}
