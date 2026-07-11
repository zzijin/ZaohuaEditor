using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using ZaohuaEditor.Core.Models;
using ZaohuaEditor.Core.Services;

namespace ZaohuaEditor.GUI.ViewModels;

public partial class InventoryViewModel : ViewModel
{
    private readonly SaveFileService _saveFileService;
    private readonly ItemDatabase _itemDatabase;
    private readonly ILogger<InventoryViewModel> _logger;

    // ---- Type categories for the picker ----
    public class TypeCategory(int Id, string Name, int[] TypeIds) : ObservableObject
    {
        public int Id { get; } = Id;
        public string Name { get; } = Name;
        public int[] TypeIds { get; } = TypeIds;

        private bool _isSelected;
        public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }
    }
    public static readonly TypeCategory[] TypeCategories =
    [
        new(0,  "全部", []),
        new(10, "装备", [101, 102, 103, 104]),
        new(20, "法宝", [151, 152, 161]),
        new(30, "丹药", [241, 242, 243, 244, 245, 246]),
        new(40, "灵草", [342]),
        new(50, "材料", [361, 363, 364]),
        new(60, "功法", [201, 202, 203, 204, 205, 206]),
        new(70, "术法", [221, 222, 223, 224, 225, 226]),
        new(80, "符箓", [261, 262, 263, 264]),
        new(90, "货币", [905]),
        new(100,"丹炉", [906]),
        new(110,"其他", []), // catch-all
    ];

    [ObservableProperty]
    private ObservableCollection<InventoryItem> _items = [];

    [ObservableProperty]
    private string _statusText = "未加载存档";

    // ---- Inventory search ----
    [ObservableProperty]
    private string _searchText = "";

    // ---- View switching ----
    [ObservableProperty]
    private int _currentView; // 0=背包编辑, 1=添加道具

    [ObservableProperty]
    private string _pickerSearchText = "";

    [ObservableProperty]
    private int _selectedCategoryId = -1;

    private List<ItemEntry> _allEntries = [];

    // Picker wrapper with per-row quantity
    public class PickerItem : ObservableObject
    {
        private readonly ItemEntry _entry;
        public PickerItem(ItemEntry entry) { _entry = entry; }
        public ItemEntry Entry => _entry;
        public int SedId => _entry.SedId;
        public string Name => _entry.Name;
        public int TypeId => _entry.TypeId;
        public string GradeName => _entry.GradeName;
        public string Des => _entry.Des;
        public string EffDes => _entry.EffDes;
        public int Price => _entry.Price;
        public int MaxCount => _entry.MaxCount;

        private int _quantity = 1;
        public int Quantity { get => _quantity; set => SetProperty(ref _quantity, Math.Max(1, value)); }
    }

    private List<PickerItem> _filteredEntries = [];
    public List<PickerItem> FilteredEntries
    {
        get => _filteredEntries;
        set => SetProperty(ref _filteredEntries, value);
    }

    public InventoryViewModel(SaveFileService saveFileService, ItemDatabase itemDatabase, ILogger<InventoryViewModel> logger)
    {
        _saveFileService = saveFileService;
        _itemDatabase = itemDatabase;
        _logger = logger;
        _saveFileService.SaveDataChanged += () => LoadFromSaveCommand.Execute(null);
        if (_saveFileService.CurrentSave != null)
            LoadFromSaveCommand.Execute(null);
    }

    // ---- Load ----

    [RelayCommand]
    private void LoadFromSave()
    {
        var save = _saveFileService.CurrentSave;
        if (save == null)
        {
            StatusText = "请先在存档管理加载存档";
            return;
        }

        var playerItems = save.GetPlayerItems();
        var itemList = new List<InventoryItem>();

        foreach (var item in playerItems)
        {
            var sedId = item.ItemId?.SedId ?? 0;
            var entry = _itemDatabase.GetItem(sedId);
            itemList.Add(new InventoryItem
            {
                Id = item.Id,
                SedId = sedId,
                Name = entry?.Name ?? $"道具#{sedId}",
                TypeName = GetTypeName(entry?.TypeId ?? 0),
                GradeName = entry?.GradeName ?? "",
                Des = entry?.Des ?? "",
                EffDes = entry?.EffDes ?? "",
                MaxCount = entry?.MaxCount ?? 1,
                Flag = item.Flag,
                HaveCount = item.HaveCount,
                UseCount = item.UseCount,
                IsLock = item.IsLock,
                IsWaitSale = item.IsWaitSale,
            });
        }

        Items = new ObservableCollection<InventoryItem>(itemList.OrderBy(i => i.Flag).ThenBy(i => i.Name));
        SearchText = "";
        StatusText = itemList.Count > 0 ? $"已加载 {itemList.Count} 个道具" : "未加载道具";

        _logger.LogInformation("Loaded {ItemCount} inventory items from save.", itemList.Count);
    }

    // ---- Inventory filter ----

    partial void OnSearchTextChanged(string value)
    {
        var view = CollectionViewSource.GetDefaultView(Items);
        if (string.IsNullOrWhiteSpace(value))
            view.Filter = null;
        else
            view.Filter = item => item is InventoryItem inv &&
                (inv.Name.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                 inv.SedId.ToString() == value);
    }

    // ---- Picker filter ----

    partial void OnSelectedCategoryIdChanged(int value)
    {
        ApplyPickerFilter();
    }

    partial void OnPickerSearchTextChanged(string value)
    {
        ApplyPickerFilter();
    }

    [RelayCommand]
    private void ShowBackpackView()
    {
        CurrentView = 0;
    }

    [RelayCommand]
    private void ShowAddItemView()
    {
        CurrentView = 1;
        _allEntries = _itemDatabase.AllItems
            .OrderBy(e => e.TypeId)
            .ThenBy(e => e.GradeId)
            .ThenBy(e => e.Name)
            .ToList();
        PickerSearchText = "";
        SelectedCategoryId = -1; // force change so OnSelectedCategoryIdChanged fires even for 0
        SelectCategory(0);
    }

    [RelayCommand]
    private void SelectCategory(int categoryId)
    {
        SelectedCategoryId = categoryId;
        foreach (var c in TypeCategories)
            c.IsSelected = c.Id == categoryId;
    }

    private void ApplyPickerFilter()
    {
        var cat = TypeCategories.FirstOrDefault(c => c.Id == SelectedCategoryId);
        var query = _allEntries.AsEnumerable();

        // Type filter
        if (cat != null && cat.TypeIds.Length > 0)
            query = query.Where(e => cat.TypeIds.Contains(e.TypeId));
        else if (cat?.Id == 110) // 其他
            query = query.Where(e => !TypeCategories.Where(c => c.TypeIds.Length > 0).SelectMany(c => c.TypeIds).Contains(e.TypeId));

        // Text filter
        var text = PickerSearchText?.Trim();
        if (!string.IsNullOrEmpty(text))
        {
            if (int.TryParse(text, out var sid))
                query = query.Where(e => e.SedId == sid || e.Name.Contains(text, StringComparison.OrdinalIgnoreCase));
            else
                query = query.Where(e => e.Name.Contains(text, StringComparison.OrdinalIgnoreCase));
        }

        FilteredEntries = query.Take(200).Select(e => new PickerItem(e)).ToList();
    }

    // ---- Add / Remove ----

    [RelayCommand]
    private void AddSelectedItem(int sedId)
    {
        var save = _saveFileService.CurrentSave;
        if (save?.PackStoList == null)
        {
            StatusText = "请先在存档管理加载存档";
            return;
        }

        var entry = _itemDatabase.GetItem(sedId);
        var maxCount = entry?.MaxCount ?? 1;
        if (maxCount <= 0) maxCount = 1;

        var pickerItem = FilteredEntries.FirstOrDefault(p => p.SedId == sedId);
        var quantity = Math.Min(pickerItem?.Quantity ?? 1, maxCount);

        var maxId = save.PackStoList.Count > 0 ? save.PackStoList.Max(p => p.Id) : 0;
        var newItem = new PackSto
        {
            Id = maxId + 1,
            ItemId = new BlendId { BlendEnum = 3, SedId = sedId },
            NpcStoId = 10000,
            Flag = 0,
            Seq = maxId + 1,
            GetTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            HaveCount = quantity,
            IsNew = false,
            IsLock = false,
            IsWaitSale = false,
            IsBattleTemporary = false
        };
        save.PackStoList.Add(newItem);

        _saveFileService.MarkPacksModified();

        Items.Add(new InventoryItem
        {
            Id = newItem.Id,
            SedId = sedId,
            Name = entry?.Name ?? $"道具#{sedId}",
            TypeName = GetTypeName(entry?.TypeId ?? 0),
            GradeName = entry?.GradeName ?? "",
            Des = entry?.Des ?? "",
            EffDes = entry?.EffDes ?? "",
            MaxCount = maxCount,
            Flag = 0,
            HaveCount = quantity,
        });

        StatusText = $"已添加: {entry?.Name ?? $"道具#{sedId}"} x{quantity}";

        _logger.LogInformation("Added item: sedId={SedId}, name={Name}, id={ItemId}, qty={Qty}", sedId, entry?.Name, newItem.Id, quantity);
    }

    [RelayCommand]
    private void RemoveItem(int itemId)
    {
        var save = _saveFileService.CurrentSave;
        if (save?.PackStoList == null) return;

        var packItem = save.PackStoList.FirstOrDefault(p => p.Id == itemId);
        if (packItem != null)
            save.PackStoList.Remove(packItem);

        _saveFileService.MarkPacksModified();

        var vmItem = Items.FirstOrDefault(i => i.Id == itemId);
        if (vmItem != null)
        {
            Items.Remove(vmItem);
            StatusText = $"已删除: {vmItem.Name}";
            _logger.LogWarning("Removed item: sedId={SedId}, name={Name}, id={ItemId}", vmItem.SedId, vmItem.Name, itemId);
        }
        else
        {
            _logger.LogWarning("RemoveItem: item with id={ItemId} not found in view model.", itemId);
        }
    }

    // ---- Apply ----

    [RelayCommand]
    private void ApplyChanges()
    {
        var save = _saveFileService.CurrentSave;
        if (save == null) return;

        // Compute total spirit stone value: 下品×1 + 中品×110 + 上品×1100
        var totalStones = 0;
        foreach (var item in Items)
        {
            totalStones += item.SedId switch
            {
                990005 => item.HaveCount * 1,     // 下品灵石
                992028 => item.HaveCount * 110,   // 中品灵石
                992149 => item.HaveCount * 1100,  // 上品灵石
                _ => 0
            };
        }

        if (save.PlayerSto != null)
        {
            save.PlayerSto.TreeMoney = totalStones;
            save.PlayerSto.TreeAllMoney = totalStones;
        }

        var npc = save.GetPlayerNpc();
        if (npc != null)
            npc.Money = totalStones;

        if (save.PackStoList != null)
        {
            foreach (var item in Items)
            {
                var packItem = save.PackStoList.FirstOrDefault(p => p.Id == item.Id);
                if (packItem != null)
                {
                    packItem.Flag = item.Flag;
                    packItem.HaveCount = Math.Max(item.HaveCount, 0);
                    packItem.UseCount = item.UseCount;
                    packItem.IsLock = item.IsLock;
                    packItem.IsWaitSale = item.IsWaitSale;
                }
            }
        }

        // Collect all slot conflicts
        var conflicts = new List<string>();
        foreach (var item in Items)
        {
            if (item.Flag != 0 && Items.Any(i =>
                i.Id != item.Id && i.Flag == item.Flag && InventoryItem.IsEquipmentSlot(item.Flag)))
            {
                conflicts.Add(InventoryItem.GetSlotName(item.Flag));
            }
        }

        StatusText = conflicts.Distinct().Any()
            ? $"警告: 槽位冲突 - {string.Join(", ", conflicts.Distinct())}"
            : "更改已应用（需在存档管理页面点击保存后生效）";

        _saveFileService.MarkPacksModified();
        _saveFileService.MarkNpcsModified(); // money fields are on NPC

        if (conflicts.Distinct().Any())
            _logger.LogWarning("Slot conflicts detected on apply: {Conflicts}", string.Join(", ", conflicts.Distinct()));
        else
            _logger.LogInformation("Inventory changes applied successfully.");
    }

    // ---- Type name helper ----

    public static string GetTypeName(int typeId) => typeId switch
    {
        101 => "头盔", 102 => "衣服", 103 => "鞋子", 104 => "饰品",
        151 => "法宝", 152 => "法宝", 161 => "法宝",
        201 => "心法", 202 => "武技", 203 => "功法", 204 => "功法", 205 => "功法", 206 => "功法",
        221 => "术法", 222 => "术法", 223 => "术法", 224 => "术法", 225 => "术法", 226 => "术法",
        241 => "丹药", 242 => "丹药", 243 => "丹药", 244 => "丹药", 245 => "丹药", 246 => "丹药",
        261 => "符箓", 262 => "符箓", 263 => "符箓", 264 => "符箓",
        342 => "灵草",
        361 => "材料", 363 => "材料", 364 => "材料",
        905 => "货币", 906 => "丹炉",
        901 => "任务", 902 => "任务", 903 => "任务", 904 => "任务", 907 => "任务", 908 => "任务",
        920 => "测试",
        _ => $"类型{typeId}"
    };
}

public partial class InventoryItem : ObservableObject
{
    public int Id { get; set; }
    public int SedId { get; set; }
    public string Name { get; set; } = "";
    public string TypeName { get; set; } = "";
    public string GradeName { get; set; } = "";
    public string Des { get; set; } = "";
    public string EffDes { get; set; } = "";
    public int MaxCount { get; set; } = 1;

    private int _flag;
    public int Flag
    {
        get => _flag;
        set
        {
            if (SetProperty(ref _flag, value))
                OnPropertyChanged(nameof(FlagText));
        }
    }

    public string FlagText => GetSlotName(Flag);

    private int _haveCount;
    public int HaveCount { get => _haveCount; set => SetProperty(ref _haveCount, Math.Max(value, 0)); }

    private int _useCount;
    public int UseCount { get => _useCount; set => SetProperty(ref _useCount, value); }

    private bool _isLock;
    public bool IsLock { get => _isLock; set => SetProperty(ref _isLock, value); }

    private bool _isWaitSale;
    public bool IsWaitSale { get => _isWaitSale; set => SetProperty(ref _isWaitSale, value); }

    public static string GetSlotName(int flag) => flag switch
    {
        0 => "背包",
        1 => "道具槽1", 2 => "道具槽2",
        19 => "法宝",
        101 => "头盔", 102 => "衣服", 103 => "鞋子",
        104 => "饰品", 105 => "饰品", 106 => "饰品",
        202 => "丹炉",
        _ => $"槽位{flag}"
    };

    public static bool IsEquipmentSlot(int flag) => flag switch
    {
        >= 1 and <= 6 => true,
        19 => true,
        >= 101 and <= 106 => true,
        202 => true,
        _ => false
    };
}
