using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static PlotData;

public class FarmPlot : MonoBehaviour
{
    // Initialization
    [SerializeField] private string _name = "Small Plot";
    [SerializeField] private int _price = 100;

    [Header("Plant Groups")]
    [SerializeField] private PlantGroup _wheatGroup;
    [SerializeField] private PlantGroup _secondGroup;
    [SerializeField] private PlantGroup _thirdGroup;

    public PlotStates CurrentState { private set; get; } = PlotStates.None;
    public string Name { private set; get; }
    public int Price { private set; get; } 
    public int Yield { private set; get; } = 0;

    private Player _player;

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
    public float Condition { private set; get; } = 100;
    public float Irrigation { private set; get; } = 0;
    private int _pestCount = 0;
    private int _weedCount = 0;

    private string _directory;
    private string _file;
    private bool _isLoading = false;
    private bool _initialLoadComplete = false;

    // Runtime
    private bool _inRange = false;

    // Development
    private int _temp_playerFunds = 999999999/*0*/;

    private void Awake()
    {
        Name = _name;
        Price = _price;
    }

    private void OnEnable()
    {
        if (CurrentState == PlotStates.None && _player != null) DetermineState();
    }

    private void Start()
    {
        _player = FindFirstObjectByType<Player>();
        DetermineCropAmount();
        StartCoroutine(DetermineState());
    }

    private void Update()
    {
        if (TimeLeft > 0)
        {
            TimeLeft -= Time.deltaTime;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            _inRange = true;
            OnInRangeChanged?.Invoke(_inRange);
        }
    }

    private IEnumerator DetermineState()
    {
        yield return new WaitUntil(() => _initialLoadComplete);

        PlotStates state = PlotStates.None;
        if (!IsPurchased) state = PlotStates.Unpurchased;
        if (IsPurchased) state = PlotStates.Purchased;
        if (TimeLeft > 0) state = PlotStates.Growing;

        if (state != CurrentState) SetCurrentState(state);
    }

    private void SetCurrentState(PlotStates state)
    {
        UnassignInputs();

        CurrentState = state;
        switch (CurrentState)
        {
            case PlotStates.Unpurchased:
                IsPurchased = false;
                break;

            case PlotStates.Purchased:
                IsPurchased = true;
                break;

            case PlotStates.Growing:
                SetPlantScales();
                break;

            default: break;
        }

        OnStateChanged?.Invoke();

        AssignInputs();
    }

    private void DetermineCropAmount()
    {
        Yield = _wheatGroup.GetCount();

        bool validationFailed = false;

        validationFailed = _secondGroup.GetCount() != Yield;
        validationFailed = _thirdGroup.GetCount() != Yield;

        if (validationFailed) Debug.LogWarning($"Crop amount inconsistency detected in plot {_plotID}");
    }

    private void TryPurchase()
    {
        if (!_inRange) return;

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

    private void TryPlant()
    {
        if (!_inRange) return;

        if (CurrentCrop switch
        {
            CropTypes.Wheat => FarmManager.Instance.WheatSeeds,
            CropTypes.Second => FarmManager.Instance.SecondSeeds,
            CropTypes.Third => FarmManager.Instance.ThirdSeeds,
            _ => 0
        } 
        < Yield / FarmManager.Instance.CropsPerSeed)
        {
            OnPlantingFailed?.Invoke();
        }
        else
        {
            switch (CurrentCrop)
            {
                case CropTypes.Wheat: 
                    FarmManager.Instance.WheatSeeds -= Yield / FarmManager.Instance.CropsPerSeed; 
                    TimeLeft = FarmManager.Instance.WHEAT_GROW_TIME;
                    break;

                case CropTypes.Second: 
                    FarmManager.Instance.SecondSeeds -= Yield / FarmManager.Instance.CropsPerSeed;
                    TimeLeft = FarmManager.Instance.SECOND_GROW_TIME;
                    break;

                case CropTypes.Third: 
                    FarmManager.Instance.ThirdSeeds -= Yield / FarmManager.Instance.CropsPerSeed;
                    TimeLeft = FarmManager.Instance.THIRD_GROW_TIME;
                    break;

                default: break;
            }

            SetPlantScales();
            SetCurrentState(PlotStates.Growing);
        }
    }

    private void SetPlantScales()
    {
        switch (CurrentCrop)
        {
            case CropTypes.Wheat:
                _wheatGroup.SetPlantScales(0.1f);
                _wheatGroup.gameObject.SetActive(true);
                break;

            case CropTypes.Second:
                _secondGroup.SetPlantScales(0.1f);
                _secondGroup.gameObject.SetActive(true);
                break;

            case CropTypes.Third:
                _thirdGroup.SetPlantScales(0.1f);
                _thirdGroup.gameObject.SetActive(true);
                break;

            default: break;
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

    private void OnDisable()
    {
        UnassignInputs();
        CurrentState = PlotStates.None;
    }

    #region Helpers
    private void AssignInputs()
    {
        switch (CurrentState)
        {
            case PlotStates.Unpurchased:
                _player.Controls.Viva.UniversalInteractHold.performed += context => TryPurchase();
                break;

            case PlotStates.Purchased:
                _player.Controls.Viva.InteractLeft.performed += context => ChangeSeedSelection(false);
                _player.Controls.Viva.InteractRight.performed += context => ChangeSeedSelection(true);
                _player.Controls.Viva.UniversalInteractHold.performed += context => TryPlant();
                break;

            default: break;
        }
    }

    private void UnassignInputs()
    {
        switch (CurrentState)
        {
            case PlotStates.Unpurchased: 
                _player.Controls.Viva.UniversalInteractHold.performed -= context => TryPurchase(); 
                break;

            case PlotStates.Purchased:
                _player.Controls.Viva.InteractLeft.performed -= context => ChangeSeedSelection(false);
                _player.Controls.Viva.InteractRight.performed -= context => ChangeSeedSelection(true);
                _player.Controls.Viva.UniversalInteractHold.performed -= context => TryPlant();
                break;

           default: break;
        }
    }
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
                _pestCount = plot.PestCount;
                _weedCount = plot.WeedCount;
            }
        }

        _isLoading = false;
        _initialLoadComplete = true;
    }

    public IEnumerator SavePlotData()
    {
        if (_isLoading) yield break;

        _isLoading = true;

        if (TimeLeft <= 0) CurrentCrop = (CropTypes)1;

        Plot data = new()
        {
            ID = _plotID,
            IsPurchased = this.IsPurchased,
            CurrentCrop = this.CurrentCrop,
            TimeLeft = this.TimeLeft,
            Condition = this.Condition,
            Irrigation = this.Irrigation,
            PestCount = _pestCount,
            WeedCount = _weedCount,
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
}
