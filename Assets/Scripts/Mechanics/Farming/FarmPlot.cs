using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static PlotData;

public class FarmPlot : MonoBehaviour
{
    // Initialization
    [Header("Setup")]
    [SerializeField] private string _name = "Small Plot";
    [SerializeField] private int _price = 100;
    [SerializeField][Min(0.01f)] private float _plotArea = 7.5f;

    [Header("Crop Groups")]
    [SerializeField] private CropGroup _wheatGroup;
    [SerializeField] private CropGroup _secondGroup;
    [SerializeField] private CropGroup _thirdGroup;

    public PlotStates CurrentState { private set; get; } = PlotStates.None;
    public string Name { private set; get; }
    public int Price { private set; get; } 
    public int Yield { private set; get; } = 0;

    private Player _player;
    private FarmingUIPanel _plotUIPanel;

    // Actions
    public Action OnStateChanged;
    public Action OnPurchaseFailed;
    public Action<bool> OnInRangeChanged;
    public Action<bool> OnSeedSelectionChanged;
    public Action OnPlantingFailed;

    // Persistense
    [Header("Persistence")]
    [SerializeField] private int _plotID;
    public bool IsPurchased { private set; get; } = false;
    public CropTypes CurrentCrop { private set; get; } = CropTypes.None;
    public float TimeLeft { private set; get; } = 0;
    public int Condition { private set; get; } = 10;
    public float Irrigation { private set; get; } = 0;
    public int PestCount = 0;
    private float _pestTimer = 0;
    public int WeedCount = 0;
    private float _weedTimer = 0;

    private string _directory;
    private string _file;
    private bool _isLoading = false;
    private bool _initialLoadComplete = false;

    // Runtime
    private bool _inRange = false;
    private float _totalGrowTime = 0f;
    private float _nextPhasePercent = 1f;

    // Constants
    private const float PHASE_GAP = 0.25f;
    private const float MULTIPLIER_MIN = 0.35f;
    private const float MULTIPLIER_MAX = 1.5f;
    private const float IRRIGATION_RATE = 5f;
    private const float EVAPORATION_RATE = 0.02f;
    private const float PEST_SPAWN_SPACING = 388800/60/6/60;

    // Development
    private int _temp_playerFunds = 999999999/*0*/;

    private void Awake()
    {
        Name = _name;
        Price = _price;
    }

    private void Start()
    {
        _player = FindFirstObjectByType<Player>();
        DetermineCropAmount();
        StartCoroutine(DetermineState());
    }

    private void Update()
    {
        UpdatePlot();
    }

    private IEnumerator DetermineState()
    {
        yield return new WaitUntil(() => _initialLoadComplete);

        PlotStates state = PlotStates.None;
        if (!IsPurchased) state = PlotStates.Unpurchased;
        if (IsPurchased) state = PlotStates.Purchased;
        if (TimeLeft > 0) state = PlotStates.Growing;
        if (TimeLeft < 0) state = PlotStates.Waiting;

        SetCurrentState(state);
    }

    private void SetCurrentState(PlotStates state)
    {
        if (CurrentState == state) return;

        UnassignInputs();

        CurrentState = state;
        switch (CurrentState)
        {
            case PlotStates.Unpurchased:
                IsPurchased = false;
                break;

            case PlotStates.Purchased:
                IsPurchased = true;
                CurrentCrop = 0;
                break;

            case PlotStates.Growing:
                PlantCrops();
                DetermineNextPhasePercent();
                SetPlantScales(1 - _nextPhasePercent);
                SpawnPests();
                break;

            case PlotStates.Waiting:
                PlantCrops();
                SetPlantScales(1);
                break;

            default: break;
        }

        if (CurrentState == PlotStates.Growing)
        {
            _plotUIPanel?.UpdatePanel_Growing(GetCompletionPercent(), Irrigation, Condition);
        }
        else _plotUIPanel?.UpdatePanel(CurrentState);

        OnStateChanged?.Invoke();

        AssignInputs();

        Debug.Log($"Plot state set to '{CurrentState}'");
    }

    private void PurchaseActionPerformed()
    {
        if (!_inRange || IsPurchased) return;

        if (_temp_playerFunds < _price) OnPurchaseFailed?.Invoke();
        else
        {
            _temp_playerFunds -= _price;
            SetCurrentState(PlotStates.Purchased);
        }
    }

    private void ChangeSeedSelection(bool isRightInteraction)
    {
        if (!_inRange) return;

        if (!isRightInteraction && (int)CurrentCrop > 0) CurrentCrop--;
        else if (isRightInteraction && (int)CurrentCrop < ((int)CropTypes.None) - 1) CurrentCrop++;
        else return;

        OnSeedSelectionChanged?.Invoke(isRightInteraction);
    }

    private void PlantActionPerformed()
    {
        if (!_inRange || TimeLeft > 0) return;

        if (CurrentCrop switch
        {
            CropTypes.Wheat => FarmManager.Instance.WheatSeeds,
            CropTypes.Second => FarmManager.Instance.SecondSeeds,
            CropTypes.Third => FarmManager.Instance.ThirdSeeds,
            _ => 0
        } 
        < Yield / FarmManager.Instance.CROPS_PER_SEED)
        {
            OnPlantingFailed?.Invoke();
        }
        else
        {
            SetCurrentState(PlotStates.Growing);

            TimeLeft = _totalGrowTime;
            _nextPhasePercent = 1f;
            SetPlantScales(0.1f);
            DeterminePestTimer();
        }
    }

    private void PlantCrops()
    {
        switch (CurrentCrop)
        {
            case CropTypes.Wheat:
                FarmManager.Instance.WheatSeeds -= Yield / FarmManager.Instance.CROPS_PER_SEED;
                _totalGrowTime = FarmManager.Instance.WHEAT_GROW_TIME;
                _wheatGroup.gameObject.SetActive(true);
                break;

            case CropTypes.Second:
                FarmManager.Instance.SecondSeeds -= Yield / FarmManager.Instance.CROPS_PER_SEED;
                _totalGrowTime = FarmManager.Instance.SECOND_GROW_TIME;
                _secondGroup.gameObject.SetActive(true);
                break;

            case CropTypes.Third:
                FarmManager.Instance.ThirdSeeds -= Yield / FarmManager.Instance.CROPS_PER_SEED;
                _totalGrowTime = FarmManager.Instance.THIRD_GROW_TIME;
                _thirdGroup.gameObject.SetActive(true);
                break;

            default: break;
        }
    }

    private void SetPlantScales(float scale)
    {
        scale = scale == 0 ? 0.1f : scale;

        switch (CurrentCrop)
        {
            case CropTypes.Wheat:
                _wheatGroup.SetPlantScales(scale);
                break;

            case CropTypes.Second:
                _secondGroup.SetPlantScales(scale);
                break;

            case CropTypes.Third:
                _thirdGroup.SetPlantScales(scale);
                break;

            default: break;
        }

        _nextPhasePercent = Mathf.Clamp01(_nextPhasePercent -= PHASE_GAP);
    }

    private void UpdatePlot()
    {
        float multiplier = 75 + (Irrigation * 0.75f);
        multiplier /= 100;
        multiplier = Mathf.Clamp(multiplier, MULTIPLIER_MIN, MULTIPLIER_MAX);

        if (Irrigation > 0) Irrigation -= Time.deltaTime * EVAPORATION_RATE;

        if (CurrentState == PlotStates.Growing)
        {
            _plotUIPanel?.UpdatePanel_Growing(GetCompletionPercent(), Irrigation, Condition);

            if (TimeLeft > 0) TimeLeft -= Time.deltaTime * multiplier;
            if (TimeLeft < _totalGrowTime * _nextPhasePercent) SetPlantScales(1 - _nextPhasePercent);
            if (TimeLeft <= 0 && CurrentState == PlotStates.Growing) SetCurrentState(PlotStates.Waiting);

            if (_pestTimer > 0) _pestTimer -= Time.deltaTime;
            if (_pestTimer <= 0) SpawnPest();
        }
    }

    private void SpawnPest()
    {
        CropGroup currentCropGroup = DetermineCurrentCropGroup();

        if (PestCount >= Yield / FarmManager.Instance.CROPS_PER_PEST) return;

        Vector3 position = GetRandomPlotPosition();

        GameObject pest = Instantiate(FarmManager.Instance.PestPrefab, transform);
        pest.GetComponent<PlotPest>().SetFarmPlot(this);
        pest.transform.localPosition = position;

        pest.transform.Rotate(Vector3.right * UnityEngine.Random.Range(0, 360f));

        PestCount++;
        DeterminePestTimer();
    }

    #region Helpers
    private void OnEnable()
    {
        if (CurrentState == PlotStates.None && _player != null) StartCoroutine(DetermineState());
    }

    private void OnDisable()
    {
        UnassignInputs();
        CurrentState = PlotStates.None;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            _inRange = true;
            OnInRangeChanged?.Invoke(_inRange);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            _inRange = false;
            OnInRangeChanged?.Invoke(_inRange);
        }
    }

    private void AssignInputs()
    {
        switch (CurrentState)
        {
            case PlotStates.Unpurchased:
                _player.Controls.Viva.UniversalInteractHold.performed += context => PurchaseActionPerformed();
                break;

            case PlotStates.Purchased:
                _player.Controls.Viva.InteractLeft.performed += context => ChangeSeedSelection(false);
                _player.Controls.Viva.InteractRight.performed += context => ChangeSeedSelection(true);
                _player.Controls.Viva.UniversalInteractHold.performed += context => PlantActionPerformed();
                break;

            default: break;
        }
    }

    private void UnassignInputs()
    {
        switch (CurrentState)
        {
            case PlotStates.Unpurchased: 
                _player.Controls.Viva.UniversalInteractHold.performed -= context => PurchaseActionPerformed(); 
                break;

            case PlotStates.Purchased:
                _player.Controls.Viva.InteractLeft.performed -= context => ChangeSeedSelection(false);
                _player.Controls.Viva.InteractRight.performed -= context => ChangeSeedSelection(true);
                _player.Controls.Viva.UniversalInteractHold.performed -= context => PlantActionPerformed();
                break;

           default: break;
        }
    }

    public void AssignUIPanel(FarmingUIPanel panel) => _plotUIPanel = panel;

    private void DetermineNextPhasePercent()
    {
        float num = 0;
        while (num < TimeLeft / _totalGrowTime)
        {
            num += PHASE_GAP;
        }
        _nextPhasePercent = num;
    }

    private void DetermineCropAmount()
    {
        Yield = _wheatGroup.GetCount();

        bool validationFailed = false;

        validationFailed = _secondGroup.GetCount() != Yield;
        validationFailed = _thirdGroup.GetCount() != Yield;

        Condition = 10 * Yield;

        if (validationFailed) Debug.LogWarning($"Crop amount inconsistency detected in plot {_plotID}");
    }

    private float GetCompletionPercent()
    {
        return Mathf.Round((1 - (TimeLeft / _totalGrowTime)) * 100);
    }

    public void Irrigate()
    {
        if (Irrigation < 100) Irrigation += IRRIGATION_RATE / Yield;
    }

    private void DeterminePestTimer() => _pestTimer = (1 + UnityEngine.Random.value) * PEST_SPAWN_SPACING / DetermineCurrentCropGroup().GetCount();

    private CropGroup DetermineCurrentCropGroup()
    {
        return CurrentCrop switch
        {
            CropTypes.Wheat => _wheatGroup,
            CropTypes.Second => _secondGroup,
            CropTypes.Third => _thirdGroup,
            _ => null
        };
    }

    private void SpawnPests()
    {
        CropGroup currentCropGroup = DetermineCurrentCropGroup();

        if (PestCount > currentCropGroup.GetCount()) return;

        for (int i = 0; i < PestCount; i++)
        {
            Vector3 position = GetRandomPlotPosition();

            Instantiate(FarmManager.Instance.PestPrefab, position, Quaternion.identity)
            .GetComponent<PlotPest>()
            .SetFarmPlot(this);
        }
    }
    private Vector3 GetRandomPlotPosition()
    {
        float x = UnityEngine.Random.Range(0, -_plotArea);
        float y = UnityEngine.Random.Range(0, -_plotArea);

        return new Vector3(x, y);
    }

    public void DamagePlot(int damage) => Condition -= damage;
    #endregion

    #region Persistence
    private void GetDataDirectory()
    {
        if (Application.isEditor || Application.platform == RuntimePlatform.WindowsPlayer)
        {
            string buildFolder = Directory.GetParent(Application.dataPath).FullName;
            _directory = Path.Combine(buildFolder, FarmManager.Instance.DIRECTORY_PATH);
        }
        else if (Application.platform == RuntimePlatform.Android)
        {
            _directory = Path.Combine(Application.persistentDataPath, FarmManager.Instance.DIRECTORY_PATH);
        }
    }

    public IEnumerator LoadPlotData()
    {
        // Fetch file
        if (_isLoading) yield break;

        _isLoading = true;

        if (_directory == null) GetDataDirectory();

        if (!Directory.Exists(_directory))
        {
            Debug.LogError("Directory not found: 'Persistense'");
            _isLoading = false;
            yield break;
        }

        if (_file == null) _file = Directory.GetFiles(_directory, FarmManager.Instance.FILE_NAME)[0];

        if (_file == null || !File.Exists(_file))
        {
            Debug.LogError("File not found: FarmingData");
            _isLoading = false;
            yield break;
        }

        // Read file
        using FileStream fs = new(_file, FileMode.Open, FileAccess.Read);
        using BinaryReader reader = new(fs);

        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            Plot plot = PlotData.ReadPlotData(reader);

            if (plot.ID == _plotID)
            {
                IsPurchased = plot.IsPurchased;
                CurrentCrop = plot.CurrentCrop;
                TimeLeft = plot.TimeLeft;
                Condition = plot.Condition;
                Irrigation = plot.Irrigation;
                PestCount = plot.PestCount;
                _pestTimer = plot.PestTimer;
                WeedCount = plot.WeedCount;
                _weedTimer = plot.WeedTimer;
            }
        }

        _isLoading = false;
        _initialLoadComplete = true;
    }

    public IEnumerator SavePlotData()
    {
        if (_isLoading) yield break;

        _isLoading = true;

        if (TimeLeft <= 0) CurrentCrop = 0;

        Plot data = new()
        {
            ID = _plotID,
            IsPurchased = this.IsPurchased,
            CurrentCrop = this.CurrentCrop,
            TimeLeft = this.TimeLeft,
            Condition = this.Condition,
            Irrigation = this.Irrigation,
            PestCount = this.PestCount,
            PestTimer = _pestTimer,
            WeedCount = this.WeedCount,
            WeedTimer = _weedTimer
        };

        if (_directory == null) GetDataDirectory();

        if (!Directory.Exists(_directory))
        {
            Debug.LogError("Directory not found: 'Persistense'");
            _isLoading = false;
            yield break;
        }

        if (_file == null) _file = Directory.GetFiles(_directory, FarmManager.Instance.FILE_NAME)[0];

        if (_file == null || !File.Exists(_file))
        {
            Debug.LogError("File not found: FarmingData");
            _isLoading = false;
            yield break;
        }

        // Write
        using FileStream fs = new(_file, FileMode.Append, FileAccess.Write);
        using BinaryWriter writer = new(fs);

        PlotData.WritePlotData(writer, data);

        _isLoading = false;
    }
    #endregion

    #region Development
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.purple;
        Gizmos.matrix = transform.localToWorldMatrix;

        if (_plotArea <= 0)
        {
            Debug.LogError("Plot Area is <= 0." +
                "\nEnsure this is a positive value." +
                "\n(In case you didn't know, you're probably in debug mode.)");
            Gizmos.color = Color.red;
            Gizmos_DrawArea();
            return;
        }

        Gizmos_DrawArea();
    }

    private void Gizmos_DrawArea()
    {
        Vector3[] points =
        {
            new Vector3(0, 0),
            new Vector3(-_plotArea, 0),
            new Vector3(-_plotArea, -_plotArea),
            new Vector3(0, -_plotArea)
        };

        for (int i = 0; i < points.Length; i++)
            Gizmos.DrawLine(points[i], points[(i + 1) % points.Length]);
    }
    #endregion
}
