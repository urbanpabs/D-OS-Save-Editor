using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace D_OS_Save_Editor
{
    /// <summary>
    /// Interaction logic for Inventory.xaml
    /// </summary>
    public partial class InventoryTab
    {
        private const string PendingAddTag = "PendingAdd";
        private Player _player;

        private Brush DefaultTextBoxBorderBrush { get; }
        private Brush[] _itemRarityColor =
            {Brushes.Black, Brushes.ForestGreen, Brushes.DodgerBlue, Brushes.BlueViolet, Brushes.DeepPink, Brushes.Gold, Brushes.DimGray};

        public Player Player
        {
            get => _player;

            set
            {
                _player = value;
                UpdateForm();
            }
        }

        public InventoryTab()
        {
            InitializeComponent();
            DefaultTextBoxBorderBrush = AmountTextBox.BorderBrush;

            RarityComboBox.ItemsSource = Enum.GetValues(typeof(Item.ItemRarityType)).Cast<Item.ItemRarityType>();
        }

        public void UpdateForm()
        {
            ItemsListBox.Items.Clear();
            BoostsListBox.Items.Clear();
            PermBoostsListBox.Items.Clear();
            if (Player?.Items != null)
            {
                foreach (var i in Player.Items)
                    ItemsListBox.Items.Add(new ListBoxItem
                    {
                        Content = i.StatsName,
                        Tag = i.ItemSort,
                        Foreground = _itemRarityColor[(int)i.ItemRarity]
                    });
            }

            // Show items queued from the Add Items tab until the save is written.
            if (Player?.ItemChanges != null)
            {
                foreach (var change in Player.ItemChanges.Values)
                {
                    if (change?.ChangeType != ChangeType.Add || change.ItemTemplate == null)
                        continue;
                    var template = change.ItemTemplate;
                    ItemsListBox.Items.Add(new ListBoxItem
                    {
                        Content = $"{template.Name}  (pending add - {template.ItemRarity})",
                        Tag = PendingAddTag,
                        Foreground = Brushes.Gray,
                        FontStyle = FontStyles.Italic
                    });
                }
            }

            // check filter
            foreach (var i in ShowWrapPanel.Children)
            {
                if (i is CheckBox)
                    CheckboxEventSetter_OnClick(i, new RoutedEventArgs());
            }

            ClearItemDetailValues();
            DisableAllItemControls();
            UpdateItemActionStates();
        }

        private void ClearItemDetailValues()
        {
            foreach (var i in ValueWrapPanel.Children)
            {
                if (i is TextBox t)
                    t.Text = "";
            }
            if (RarityComboBox != null)
                RarityComboBox.SelectedIndex = -1;
        }

        private void DisableAllItemControls()
        {
            VitalityTextBox.IsEnabled = false;
            MaxVitalityPatchCheckTextBox.IsEnabled = false;
            RarityComboBox.IsEnabled = false;
            AmountTextBox.IsEnabled = false;
            LockLevelTextBox.IsEnabled = false;
            BoostsListBox.IsEnabled = false;
            DurabilityTextBox.IsEnabled = false;
            MaxDurabilityPatchCheckTextBox.IsEnabled = false;
            DurabilityCounterTextBox.IsEnabled = false;
            RepairDurabilityPenaltyTextBox.IsEnabled = false;
            LevelTextBox.IsEnabled = false;
            PermBoostsListBox.IsEnabled = false;
        }

        private void TextBoxEventSetter_OnLostFocus(object sender, RoutedEventArgs e)
        {
            if (!(sender is TextBox s)) return;
            if (s.Uid == "SearchText") return;

            var text = s.Text;
            var valid = int.TryParse(text, out int _);
            s.BorderBrush = !valid ? Brushes.Red : DefaultTextBoxBorderBrush;
        }

        private void TextBoxEventSetter_OnPreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (!(sender is TextBox s)) return;
            if (s.Uid == "SearchText") return;

            var text = s.Text.Insert(s.SelectionStart, e.Text);
            e.Handled = !int.TryParse(text, out int _);
        }

        private void ItemsListBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // clear list boxes
            BoostsListBox.Items.Clear();
            PermBoostsListBox.Items.Clear();

            var lb = sender as ListBox;
            if (lb == null || lb.SelectedIndex < 0 || Player?.Items == null || lb.SelectedIndex >= Player.Items.Length)
            {
                ClearItemDetailValues();
                DisableAllItemControls();
                UpdateItemActionStates();
                return;
            }
            var item = Player.Items[lb.SelectedIndex];


            var allowedChanges = item.GetAllowedChangeType();
            #region enable disable controls

            if (allowedChanges.Contains(nameof(item.Vitality)))
            {
                VitalityTextBox.IsEnabled = true;
                MaxVitalityPatchCheckTextBox.IsEnabled = true;
            }
            else
            {
                VitalityTextBox.IsEnabled = false;
                MaxVitalityPatchCheckTextBox.IsEnabled = false;
            }

            RarityComboBox.IsEnabled = allowedChanges.Contains(nameof(item.ItemRarity));
            AmountTextBox.IsEnabled = allowedChanges.Contains(nameof(item.Amount));
            LockLevelTextBox.IsEnabled = allowedChanges.Contains(nameof(item.LockLevel));
            BoostsListBox.IsEnabled = allowedChanges.Contains(nameof(item.Generation));

            if (allowedChanges.Contains(nameof(item.Stats)))
            {
                DurabilityTextBox.IsEnabled = true;
                MaxDurabilityPatchCheckTextBox.IsEnabled = false;
                DurabilityCounterTextBox.IsEnabled = true;
                RepairDurabilityPenaltyTextBox.IsEnabled = true;
                LevelTextBox.IsEnabled = true;
                PermBoostsListBox.IsEnabled = true;
            }
            else
            {
                DurabilityTextBox.IsEnabled = false;
                MaxDurabilityPatchCheckTextBox.IsEnabled = false;
                DurabilityCounterTextBox.IsEnabled = false;
                RepairDurabilityPenaltyTextBox.IsEnabled = false;
                LevelTextBox.IsEnabled = false;
                PermBoostsListBox.IsEnabled = false;
            }
            #endregion

#if DEBUG && LOG_ITEMXML
            Console.WriteLine(item.Xml);
#endif
            // textbox contents
            AmountTextBox.Text = item.Amount;
            LockLevelTextBox.Text = item.LockLevel;
            VitalityTextBox.Text = item.Vitality;
            MaxVitalityPatchCheckTextBox.Text = item.MaxVitalityPatchCheck;
            DurabilityTextBox.Text = item.Stats?.Durability ?? "";
            DurabilityCounterTextBox.Text = item.Stats?.DurabilityCounter ?? "";
            MaxDurabilityPatchCheckTextBox.Text = item.MaxDurabilityPatchCheck;
            RepairDurabilityPenaltyTextBox.Text = item.Stats?.RepairDurabilityPenalty ?? "";
            LevelTextBox.Text = item.Stats?.Level ?? "";

            // combobox
            RarityComboBox.SelectedIndex = (int) item.ItemRarity;

            // generation
            if (item.Generation != null)
            {
                foreach (var m in item.Generation.Boosts)
                {
                    BoostsListBox.Items.Add(m);
                }
            }

            // stats
            if (item.Stats != null)
            {
                foreach (var m in item.Stats.PermanentBoost)
                {
                    PermBoostsListBox.Items.Add($"{m.Key} - {m.Value}");
                }
            }

            UpdateItemActionStates();
        }
        
        private void CheckboxEventSetter_OnClick(object sender, RoutedEventArgs e)
        {
            var ckb = sender as CheckBox;
            if (!(ckb?.Tag is ItemSortType))
                return;

            if ((ItemSortType) ckb.Tag == ItemSortType.Other)
            {
                foreach (ListBoxItem i in ItemsListBox.Items)
                {
                    if (!(i.Tag is ItemSortType sort))
                        continue;
                    if (sort == ItemSortType.Item || sort == ItemSortType.Unique ||
                        sort == ItemSortType.Other)
                        i.Visibility = ckb.IsChecked == true && !IsFilteredOutByText(i.Content as string) ? Visibility.Visible:Visibility.Collapsed;
                }
            }
            else
            {
                foreach (ListBoxItem i in ItemsListBox.Items)
                {
                    if (!(i.Tag is ItemSortType sort))
                        continue;
                    if (sort == (ItemSortType)ckb.Tag)
                        i.Visibility = ckb.IsChecked == true && !IsFilteredOutByText(i.Content as string) ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        private bool IsFilteredOutByText(string itemName)
        {
            var isFilteredOut = false;
            itemName = itemName.ToLower();
            var searchTerms = SearchTextBox.Text.ToLower().Split(' ');
            foreach (var s in searchTerms)
            {
                if (itemName.Contains(s)) continue;

                isFilteredOut = true;
                break;
            }

            return isFilteredOut;
        }

        private void CheckAllButton_OnClick(object sender, RoutedEventArgs e)
        {
            foreach (var i in ShowWrapPanel.Children)
            {
                if (!(i is CheckBox box)) continue;
                box.IsChecked = true;
                CheckboxEventSetter_OnClick(i, new RoutedEventArgs());
            }
        }

        private void UncheckAllButtonBase_OnClick(object sender, RoutedEventArgs e)
        {
            foreach (var i in ShowWrapPanel.Children)
            {
                if (!(i is CheckBox box)) continue;
                box.IsChecked = false;
                CheckboxEventSetter_OnClick(i, new RoutedEventArgs());
            }
        }

        private void ApplyChangesButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (ItemsListBox.SelectedIndex < 0 || Player?.Items == null ||
                ItemsListBox.SelectedIndex >= Player.Items.Length)
                return;

            try
            {
                // apply changes to a copy of the item
                var item = Player.Items[ItemsListBox.SelectedIndex].DeepClone();
                var allowedChanges = item.GetAllowedChangeType();
                if (allowedChanges.Contains(nameof(item.Amount)))
                    item.Amount = AmountTextBox.Text;

                if (allowedChanges.Contains(nameof(item.LockLevel)))
                    item.LockLevel = LockLevelTextBox.Text;

                if (allowedChanges.Contains(nameof(item.Vitality)))
                {
                    item.Vitality = VitalityTextBox.Text;
                    item.MaxVitalityPatchCheck = MaxVitalityPatchCheckTextBox.Text;
                }
                
                if (allowedChanges.Contains(nameof(item.ItemRarity)) && RarityComboBox.SelectedIndex >= 0)
                    item.ItemType = ((Item.ItemRarityType) RarityComboBox.SelectedIndex).ToString();

                if (allowedChanges.Contains(nameof(item.Stats)) && item.Stats != null)
                {
                    item.Stats.Durability = DurabilityTextBox.Text;
                    item.Stats.DurabilityCounter = DurabilityCounterTextBox.Text;
                    item.Stats.RepairDurabilityPenalty = RepairDurabilityPenaltyTextBox.Text;
                    item.Stats.Level = LevelTextBox.Text;
                }

                if (allowedChanges.Contains(nameof(item.Generation)))
                {
                    if (item.Generation == null)
                    {
                        if (item.Stats == null)
                        {
                            item.Stats = new Item.StatsNode
                            {
                                Durability = "100",
                                DurabilityCounter = "8",
                                RepairDurabilityPenalty = "0",
                                Level = "1",
                                Charges = "0",
                                PermanentBoost = new Dictionary<string, string>()
                            };
                        }
                        item.Generation = new Item.GenerationNode(item.StatsName, "0");
                    }

                    item.Generation.Boosts = new List<string>();
                    foreach (string s in BoostsListBox.Items)
                    {
                        item.Generation.Boosts.Add(s);
                    }
                }

                // keep the raw XML snapshot in sync with the edited model
                item.SyncRawXmlFromModel(true);

                // add changes and apply them to the in-memory item list
                ItemOperations.RecordItemEdit(Player, ItemsListBox.SelectedIndex, item);

                // change colour
                ((ListBoxItem) ItemsListBox.Items[ItemsListBox.SelectedIndex]).Foreground =
                    _itemRarityColor[(int) item.ItemRarity];

                var tooltip = new ToolTip { Content = "Changes have been applied!" };
                ((Button) sender).ToolTip = tooltip;
                tooltip.Opened += async delegate (object o, RoutedEventArgs args)
                {
                    var s = o as ToolTip;
                    await Task.Delay(1000);
                    s.IsOpen = false;
                    await Task.Delay(1000);
                    ((Button)sender).ClearValue(ToolTipProperty);
                };
                tooltip.IsOpen = true;
            }
            catch (XmlValidationException ex)
            {
                MessageBox.Show($"Invalid value entered: {ex.Name}: {ex.Value}. No change has been applied.\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Internal error. No change has been applied.\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BoostsContextMenu_Click(object sender, RoutedEventArgs e)
        {
            switch (((MenuItem)sender).Header)
            {
                case "Add":
                    if (!TryGetSelectedItem(out _, out var selectedItem))
                    {
                        MessageBox.Show(
                            "Select an existing item in the list first, then add a modifier. (Pending added items can't be modified until you save and reopen the file.)",
                            "No item selected", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    // try pre-determine equipment type
                    var predictedKeyword = "";
                    var boostsString= BoostsListBox.Items.Cast<string>().Aggregate("", (current, s) => current + s);
                    boostsString += selectedItem.StatsName.ToLower();

                    if (boostsString!="")
                    foreach (var s in DataTable.GenerationBoostsFilterNames)
                    {
                        if (!boostsString.Contains(s)) continue;
                        switch (s)
                        {
                            case "arm":
                                predictedKeyword += "armor ";
                                break;
                            case "wpn":
                                predictedKeyword += "weapon ";
                                break;
                            default:
                                predictedKeyword += s + " ";
                                break;
                        }
                    }

                    var dlg=new AddBoostDialog(predictedKeyword);
                    dlg.ShowDialog();
                    if (dlg.DialogResult == true)
                        BoostsListBox.Items.Add(dlg.BoostText);
                    break;
                case "Copy text":
                    Clipboard.SetText((string)BoostsListBox.SelectedValue);
                    break;
                case "Delete":
                    BoostsListBox.Items.RemoveAt(BoostsListBox.SelectedIndex);
                    break;
            }
        }

        private void SearchTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            foreach (ListBoxItem i in ItemsListBox.Items)
            {
                var listBoxText = ((string)i.Content).ToLower();
                var searchTerms = SearchTextBox.Text.ToLower().Split(' ');
                var visiblily = Visibility.Visible;
                foreach (var s in searchTerms)
                {
                    if (listBoxText.Contains(s)) continue;

                    visiblily = Visibility.Collapsed;
                    break;
                }
                i.Visibility = visiblily;
            }
        }

        private void UpdateItemActionStates()
        {
            if (ItemsListBox == null)
                return;

            var hasSelection = Player?.Items != null &&
                               ItemsListBox.SelectedIndex >= 0 &&
                               ItemsListBox.SelectedIndex < Player.Items.Length;
            var hasItem = ItemClipboard.HasItem;
            var hasAttributes = ItemClipboard.HasAttributes;

            SetContextMenuItemEnabled("DuplicateItem", hasSelection);
            SetContextMenuItemEnabled("CopyItem", hasSelection);
            SetContextMenuItemEnabled("PasteItem", hasItem);
            SetContextMenuItemEnabled("CopyAttributes", hasSelection);
            SetContextMenuItemEnabled("PasteAttributes", hasSelection && hasAttributes);

            if (PasteItemButton != null)
                PasteItemButton.IsEnabled = hasItem;
        }

        private void SetContextMenuItemEnabled(string tag, bool enabled)
        {
            var menu = ItemsListBox?.ContextMenu;
            if (menu == null)
                return;
            foreach (var item in menu.Items)
            {
                if (item is MenuItem menuItem && string.Equals(menuItem.Tag as string, tag, StringComparison.Ordinal))
                    menuItem.IsEnabled = enabled;
            }
        }

        private void ItemsListBox_OnContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            UpdateItemActionStates();
        }

        private void ItemsListBox_OnPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            var listBoxItem = ItemsControl.ContainerFromElement(ItemsListBox, e.OriginalSource as DependencyObject) as ListBoxItem;
            if (listBoxItem != null)
            {
                listBoxItem.IsSelected = true;
                listBoxItem.Focus();
            }
        }

        private bool TryGetSelectedItem(out int index, out Item item)
        {
            index = ItemsListBox.SelectedIndex;
            item = null;
            if (Player?.Items == null || index < 0 || index >= Player.Items.Length)
                return false;
            item = Player.Items[index];
            return item != null;
        }

        private void DuplicateItemMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            if (!TryGetSelectedItem(out _, out var item)) return;
            try
            {
                var copy = ItemOperations.AddItemCopy(Player, item);
                RefreshAfterAddingItem(copy);
                SetHint($"Duplicated '{copy.StatsName}' into a new inventory slot.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Internal error. No item has been duplicated.\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CopyItemMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            if (!TryGetSelectedItem(out _, out var item)) return;
            ItemClipboard.CopyItem(item);
            UpdateItemActionStates();
            SetHint($"Copied '{item.StatsName}'. Switch character if desired, then use Paste item to add a copy.");
        }

        private void PasteItemMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            PasteCopiedItem();
        }

        private void PasteItemButton_OnClick(object sender, RoutedEventArgs e)
        {
            PasteCopiedItem();
        }

        private void PasteCopiedItem()
        {
            var source = ItemClipboard.GetItemSnapshot();
            if (source == null) return;
            try
            {
                var copy = ItemOperations.AddItemCopy(Player, source);
                RefreshAfterAddingItem(copy);
                SetHint($"Added a copy of '{copy.StatsName}' to {Player.Name}'s inventory.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Internal error. No item has been pasted.\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CopyAttributesMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            if (!TryGetSelectedItem(out _, out var item)) return;
            ItemClipboard.CopyAttributes(item);
            UpdateItemActionStates();
            SetHint($"Copied attributes from '{item.StatsName}'. Select the target item and use Paste attributes.");
        }

        private void PasteAttributesMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            var source = ItemClipboard.GetAttributesSnapshot();
            if (source == null || !TryGetSelectedItem(out var index, out var target)) return;
            try
            {
                var modified = ItemOperations.CreateCopyWithAttributes(source, target);
                ItemOperations.RecordItemEdit(Player, index, modified);

                if (ItemsListBox.Items[index] is ListBoxItem listBoxItem)
                {
                    listBoxItem.Content = modified.StatsName;
                    listBoxItem.Tag = modified.ItemSort;
                    listBoxItem.Foreground = _itemRarityColor[(int) modified.ItemRarity];
                }
                ItemsListBox_OnSelectionChanged(ItemsListBox, null);
                UpdateItemActionStates();
                SetHint($"Pasted attributes onto '{modified.StatsName}'.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not copy attributes to the selected item. No changes have been applied.\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RefreshAfterAddingItem(Item addedItem)
        {
            UpdateForm();
            var newIndex = Player.Items.Length - 1;
            if (newIndex >= 0)
            {
                ItemsListBox.SelectedIndex = newIndex;
                if (ItemsListBox.SelectedItem is ListBoxItem listBoxItem)
                    listBoxItem.BringIntoView();
            }
            UpdateItemActionStates();
        }

        private void SetHint(string text)
        {
            if (InventoryHintTextBlock != null)
                InventoryHintTextBlock.Text = text;
        }

    }
}
