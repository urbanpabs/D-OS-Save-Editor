using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Xml;

namespace D_OS_Save_Editor
{
    /// <summary>
    /// The type of change made to the item
    /// </summary>
    public enum ChangeType { Modify, Add, Delete, Copy}
    /// <summary>
    /// Item category or type
    /// </summary>
    public enum ItemSortType { Item = 0, Potion, Armor, Weapon, Gold, Skillbook, Scroll, Granade, Food, Furniture, Loot, Quest, Tool, Unique, Book, Other, Key, Arrow }
    public class Item
    {
        #region properties
        /// <summary>
        /// Rarity of the item
        /// </summary>
        public enum ItemRarityType { Common = 0, Uncommon, Rare, Epic, Legendary, Divine, Unique}
        
        private string _flags;
        private string _isKey;
        private string _parent;
        private string _slot;
        private string _amount;
        private string _lockLevel;
        private string _vitality;
        private string _maxVitalityPatchCheck;
        private string _maxDurabilityPatchCheck;
        private string _itemType;
        private string _isGenerated;

        /// <summary>
        /// The origianl beautified xml content of the item, only available in debug mode.
        /// </summary>
        public string Xml { get; set; }

        /// <summary>
        /// The full raw XML of the item node. Kept in sync with the model so that a copy
        /// preserves every attribute and child node, including ones not edited by the UI.
        /// </summary>
        public string RawXml { get; set; }

        /// <summary>
        /// Xml node name: Inventory id of the container represented by this item (0 for normal items).
        /// </summary>
        public string Inventory { get; set; }

        /// <summary>
        /// Xml node name: Handle of the character that owns the item.
        /// </summary>
        public string Owner { get; set; }

        /// <summary>
        /// The index of the item in xml inventory node list. -1 for items that are only pending insertion.
        /// </summary>
        public int ItemXmlNodeIdx { get; set; }

        /// <summary>
        /// Item category
        /// </summary>
        public ItemSortType ItemSort { get; set; }

        /// <summary>
        /// Item rarity
        /// </summary>
        public ItemRarityType ItemRarity { get; set; }

        /// <summary>
        /// Xml node name: Flag of the item, not sure what this does.
        /// </summary>
        public string Flags
        {
            get => _flags;
            set
            {
                if (!XmlUtilities.IsLong(value))
                    throw new XmlValidationException("Flag", value);
                _flags = value;
            }
        }

        /// <summary>
        /// Xml node name: Description of the item (Xml attribute id: Description)
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Xml node name: Indicates if the item is a key or not.
        /// </summary>
        public string IsKey
        {
            get => _isKey;
            set
            {
                if (!XmlUtilities.IsBool(value))
                    throw new XmlValidationException("IsKey", value);
                _isKey = value;
            }
        }

        /// <summary>
        /// Xml node name: Name of the item (Xml attribute id: Stats)
        /// </summary>
        public string StatsName { get; set; }

        /// <summary>
        /// Xml node name: Inventory id of the item
        /// </summary>
        public string Parent
        {
            get => _parent;
            set
            {
                if (!XmlUtilities.IsLong(value))
                    throw new XmlValidationException("Parent", value);
                _parent = value;
            }
        }

        /// <summary>
        /// Xml node name: Inventory slot that the item occupies
        /// </summary>
        public string Slot
        {
            get => _slot;
            set
            {
                if (!XmlUtilities.IsUint(value))
                    throw new XmlValidationException("Slot", value);
                _slot = value;
            }
        }

        /// <summary>
        /// Xml node name: Quantity of the itme
        /// </summary>
        public string Amount
        {
            get => _amount;
            set
            {
                if (!XmlUtilities.IsUint(value))
                    throw new XmlValidationException("Amount", value);
                _amount = value;
            }
        }

        /// <summary>
        /// Xml node name: Indicates whether the item is generated or not. This property must be set to True to enable anything specified in the Generation node.
        /// </summary>
        public string IsGenerated
        {
            get => _isGenerated;
            set
            {
                if (!XmlUtilities.IsBool(value))
                    throw new XmlValidationException("IsKey", value);
                _isGenerated = value;
            }
        }

        /// <summary>
        /// Xml node name: Lock level of the tiem. only makes sense to a chest; for all other items, it is a constant 1; for unlocked chests -1
        /// </summary>
        public string LockLevel
        {
            get => _lockLevel;
            set
            {
                if (!XmlUtilities.IsInt(value))
                    throw new XmlValidationException("LockLevel", value);
                _lockLevel = value;
            }
        }

        /// <summary>
        /// Xml node name: Current hp of an item, makes sense to items such as chests; for items with no hp, it is a constant -1
        /// </summary>
        public string Vitality
        {
            get => _vitality;
            set
            {
                if (!XmlUtilities.IsInt(value))
                    throw new XmlValidationException("Vitality", value);
                _vitality = value;
            }
        }

        /// <summary>
        /// Xml node name: Max hp of an item, makes sense to items such as chests; for items with no hp, it is a constant -1
        /// </summary>
        public string MaxVitalityPatchCheck
        {
            get => _maxVitalityPatchCheck;
            set
            {
                if (!XmlUtilities.IsInt(value))
                    throw new XmlValidationException("MaxVitalityPatchCheck", value);
                _maxVitalityPatchCheck = value;
            }
        }

        /// <summary>
        /// Xml node name: Rarity of the item.
        /// </summary>
        public string ItemType
        {
            get => _itemType;
            set
            {
                if (!Enum.TryParse(
                    value[0].ToString().ToUpper() + value.Substring(1, value.Length - 1).ToLower(), out ItemRarityType ir))
                    throw new XmlValidationException("ItemType", value);

                _itemType = value;
                ItemRarity = ir;
            }
        }

        /// <summary>
        /// Xml node name: max durability of an item, makes sense to a piece of equipment
        /// </summary>
        public string MaxDurabilityPatchCheck
        {
            get => _maxDurabilityPatchCheck;
            set
            {
                if (value != null && !XmlUtilities.IsInt(value))
                    throw new XmlValidationException("MaxDurabilityPatchCheck", value);
                _maxDurabilityPatchCheck = value;
            }
        }

        /// <summary>
        /// Xml node name: the children of this node contains generated item stats and modifiers
        /// </summary>
        public GenerationNode Generation { get; set; }

        /// <summary>
        /// Xml node name: stats of the item
        /// </summary>
        public StatsNode Stats { get; set; }
        #endregion

        #region methods
        private static XmlElement FindItemAttribute(XmlNode node, string id)
        {
            return node?.SelectSingleNode($"attribute[@id='{id}']") as XmlElement;
        }

        private static string GetItemAttributeValue(XmlNode node, string id)
        {
            return FindItemAttribute(node, id)?.GetAttribute("value");
        }

        internal static void SetItemAttribute(XmlDocument doc, XmlNode parent, string id, string value, string type = null)
        {
            if (parent == null) return;
            var attr = FindItemAttribute(parent, id);
            if (value == null)
            {
                if (attr != null)
                    parent.RemoveChild(attr);
                return;
            }

            if (attr == null)
            {
                attr = doc.CreateElement("attribute");
                attr.SetAttribute("id", id);
                attr.SetAttribute("value", value);
                attr.SetAttribute("type", type ?? "22");
                XmlNode insertBefore = null;
                foreach (XmlNode child in parent.ChildNodes)
                {
                    if (child.Name != "attribute")
                    {
                        insertBefore = child;
                        break;
                    }
                }
                if (insertBefore != null)
                    parent.InsertBefore(attr, insertBefore);
                else
                    parent.AppendChild(attr);
            }
            else
            {
                attr.SetAttribute("value", value);
                if (!string.IsNullOrEmpty(type) && attr.GetAttributeNode("type") == null)
                    attr.SetAttribute("type", type);
            }
        }

        /// <summary>
        /// Apply the values held by this object to RawXml so that the raw XML stays the
        /// canonical representation of the item when it is written back to the save.
        /// </summary>
        public bool SyncRawXmlFromModel(bool markStatsIdentified = false)
        {
            if (string.IsNullOrWhiteSpace(RawXml))
                return false;

            var doc = new XmlDocument { PreserveWhitespace = true };
            doc.LoadXml(RawXml);
            var root = doc.DocumentElement;
            if (root == null)
                return false;

            SetItemAttribute(doc, root, "Flags", Flags, "5");
            SetItemAttribute(doc, root, "IsKey", IsKey, "19");
            SetItemAttribute(doc, root, "Stats", StatsName, "22");
            SetItemAttribute(doc, root, "Parent", Parent, "5");
            SetItemAttribute(doc, root, "Slot", Slot, "3");
            SetItemAttribute(doc, root, "Amount", Amount, "4");
            SetItemAttribute(doc, root, "IsGenerated", IsGenerated, "19");
            SetItemAttribute(doc, root, "LockLevel", LockLevel, "4");
            SetItemAttribute(doc, root, "Vitality", Vitality, "4");
            SetItemAttribute(doc, root, "MaxVitalityPatchCheck", MaxVitalityPatchCheck, "4");
            SetItemAttribute(doc, root, "MaxDurabilityPatchCheck", MaxDurabilityPatchCheck, "4");

            // The UI edits ItemRarity directly, so derive the serialized value from it.
            var rarityName = ItemRarity.ToString();
            _itemType = rarityName;
            SetItemAttribute(doc, root, "ItemType", rarityName, "22");

            if (Inventory != null)
                SetItemAttribute(doc, root, "Inventory", Inventory, "5");
            if (Owner != null)
                SetItemAttribute(doc, root, "owner", Owner, "5");

            var childrenNode = root.SelectSingleNode("children") as XmlElement;
            if (Stats != null || Generation != null)
            {
                if (childrenNode == null)
                {
                    childrenNode = doc.CreateElement("children");
                    root.AppendChild(childrenNode);
                }
            }

            var statsNode = root.SelectSingleNode("children/node[@id='Stats']") as XmlElement;
            if (Stats != null)
            {
                if (statsNode == null)
                {
                    // Items such as some armor/weapons may not have a Stats node yet. Create
                    // the same default equipment stats block the editor used when adding modifiers.
                    var defaultStats = new XmlDocument();
                    defaultStats.LoadXml(
                        "<node id=\"Stats\">" +
                        "<attribute id=\"IsIdentified\" value=\"1\" type=\"4\" />" +
                        "<attribute id=\"ItemType\" value=\"Common\" type=\"22\" />" +
                        "<attribute id=\"Durability\" value=\"100\" type=\"4\" />" +
                        "<attribute id=\"DurabilityCounter\" value=\"8\" type=\"4\" />" +
                        "<attribute id=\"RepairDurabilityPenalty\" value=\"0\" type=\"4\" />" +
                        "<attribute id=\"CustomRequirements\" value=\"False\" type=\"19\" />" +
                        "<attribute id=\"Level\" value=\"1\" type=\"4\" />" +
                        "<attribute id=\"Charges\" value=\"0\" type=\"4\" />" +
                        "<children><node id=\"PermanentBoost\">" +
                        "<attribute id=\"HasReflection\" value=\"False\" type=\"19\" />" +
                        "<children><node id=\"Abilities\" /></children>" +
                        "</node></children></node>");
                    statsNode = (XmlElement)doc.ImportNode(defaultStats.DocumentElement, true);
                    var existingGeneration = childrenNode.SelectSingleNode("node[@id='Generation']");
                    if (existingGeneration != null)
                        childrenNode.InsertBefore(statsNode, existingGeneration);
                    else
                        childrenNode.AppendChild(statsNode);
                }

                SetItemAttribute(doc, statsNode, "Durability", Stats.Durability, "4");
                SetItemAttribute(doc, statsNode, "DurabilityCounter", Stats.DurabilityCounter, "4");
                SetItemAttribute(doc, statsNode, "RepairDurabilityPenalty", Stats.RepairDurabilityPenalty, "4");
                SetItemAttribute(doc, statsNode, "Level", Stats.Level, "4");
                SetItemAttribute(doc, statsNode, "Charges", Stats.Charges, "4");
                SetItemAttribute(doc, statsNode, "ItemType", rarityName, "22");
                if (markStatsIdentified)
                    SetItemAttribute(doc, statsNode, "IsIdentified", "1", "4");
            }

            if (Generation != null)
            {
                var genNode = childrenNode.SelectSingleNode("node[@id='Generation']") as XmlElement;
                if (genNode == null)
                {
                    genNode = doc.CreateElement("node");
                    genNode.SetAttribute("id", "Generation");
                    childrenNode.AppendChild(genNode);
                }

                var genBase = string.IsNullOrEmpty(Generation.Base) ? StatsName : Generation.Base;
                var genLevel = Stats?.Level;
                if (string.IsNullOrEmpty(genLevel))
                    genLevel = GetItemAttributeValue(genNode, "Level") ?? "1";
                var genRandom = string.IsNullOrEmpty(Generation.Random) ? "0" : Generation.Random;

                SetItemAttribute(doc, genNode, "Base", genBase, "22");
                SetItemAttribute(doc, genNode, "ItemType", rarityName, "22");
                SetItemAttribute(doc, genNode, "Level", genLevel, "2");
                SetItemAttribute(doc, genNode, "Random", genRandom, "4");

                var genChildren = genNode.SelectSingleNode("children");
                if (genChildren == null)
                {
                    genChildren = doc.CreateElement("children");
                    genNode.AppendChild(genChildren);
                }

                if (Generation.Boosts != null)
                {
                    genChildren.RemoveAll();
                    foreach (var boostName in Generation.Boosts)
                    {
                        var boost = doc.CreateElement("node");
                        boost.SetAttribute("id", "Boost");
                        var boostAttribute = doc.CreateElement("attribute");
                        boostAttribute.SetAttribute("id", "Object");
                        boostAttribute.SetAttribute("value", boostName);
                        boostAttribute.SetAttribute("type", "22");
                        boost.AppendChild(boostAttribute);
                        genChildren.AppendChild(boost);
                    }
                }

                SetItemAttribute(doc, root, "IsGenerated", "True", "19");
                IsGenerated = "True";
            }

            RawXml = doc.DocumentElement.OuterXml;
            return true;
        }

        /// <summary>
        /// Create a deep copy of the object
        /// </summary>
        /// <returns></returns>
        public Item DeepClone()
        {
            var item = (Item) MemberwiseClone();
            try
            {
                item.Generation = Generation?.DeepClone();
                item.Stats = Stats?.DeepClone();
            }
            catch (NullReferenceException ex)
            {
                throw new ObjectNullException(ex, "Cannot clone item, because one or more list/dictionary object is null.", this);
            }

            return item;

        }

        /// <summary>
        /// Get the names of the properties that can be safely and meaningfully changed.
        /// </summary>
        /// <returns>The names of the properties</returns>
        public string GetAllowedChangeType()
        {
            var s = "";
            if (Vitality != "-1")
            {
                s += nameof(Vitality);
            }

            if (ItemSort == ItemSortType.Armor || ItemSort == ItemSortType.Weapon)
            {
                s += nameof(ItemRarity);
                s += nameof(Generation);
            }

            if (ItemSort == ItemSortType.Potion ||
                ItemSort == ItemSortType.Gold ||
                ItemSort == ItemSortType.Granade ||
                ItemSort == ItemSortType.Scroll ||
                ItemSort == ItemSortType.Food)
            {
                s += nameof(Amount);
            }

            if (ItemSort == ItemSortType.Furniture)
            {
                s += nameof(LockLevel);
            }

            // generation
            if (Generation != null)
            {
                s += nameof(Generation);
            }

            // stats
            if (Stats != null)
            {
                s += nameof(Stats);
            }

            return s;
        }
        #endregion

        #region nested class
        /// <summary>
        /// Generate an item with some fixed property set
        /// </summary>
        public class GenerateItem
        {
            public XmlDocument GenerateEquipment(string flags, string statsName, string parent, string itemType, string maxDurabilityPatchCheck, GenerationNode generation, StatsNode stats)
            {
                var doc = new XmlDocument();

                // common attributes
                var baseNode = 
                    $@"<node id=""Item"">
<attribute id=""Translate"" value=""0 0 0"" type=""12"" />
<attribute id=""Flags"" value=""{flags}"" type=""5"" />
<attribute id=""Level"" value="""" type=""22"" />
<attribute id=""Rotate"" value="" 1.00  0.00  0.00 &#xD;&#xA; 0.00  1.00  0.00 &#xD;&#xA; 0.00  0.00  1.00 &#xD;&#xA;"" type=""15"" />
<attribute id=""Scale"" value=""1"" type=""6"" />
<attribute id=""Global"" value=""True"" type=""19"" />
<attribute id=""Velocity"" value=""0 0 0"" type=""12"" />
<attribute id=""GoldValueOverwrite"" value=""-1"" type=""4"" />
<attribute id=""UnsoldGenerated"" value=""False"" type=""19"" />
<attribute id=""IsKey"" value=""False"" type=""19"" />
<attribute id=""TreasureGenerated"" value=""False"" type=""19"" />
<attribute id=""CurrentTemplate"" value=""50ebbcff-e6d7-4a02-94ba-0978adcdb024"" type=""22"" />
<attribute id=""CurrentTemplateType"" value=""0"" type=""1"" />
<attribute id=""OriginalTemplate"" value=""50ebbcff-e6d7-4a02-94ba-0978adcdb024"" type=""22"" />
<attribute id=""OriginalTemplateType"" value=""0"" type=""1"" />
<attribute id=""Stats"" value=""{statsName}"" type=""22"" />
<attribute id=""IsGenerated"" value=""True"" type=""19"" />
<attribute id=""Inventory"" value=""0"" type=""5"" />
<attribute id=""Parent"" value=""{parent}"" type=""5"" />
<attribute id=""Slot"" value=""43"" type=""3"" />
<attribute id=""Amount"" value=""1"" type=""4"" />
<attribute id=""Key"" value="""" type=""22"" />
<attribute id=""LockLevel"" value=""1"" type=""4"" />
<attribute id=""SurfaceCheckTimer"" value=""0"" type=""6"" />
<attribute id=""Vitality"" value=""-1"" type=""4"" />
<attribute id=""LifeTime"" value=""0"" type=""6"" />
<attribute id=""owner"" value=""67174634"" type=""5"" />
<attribute id=""ItemType"" value=""{itemType}"" type=""22"" />
<attribute id=""MaxVitalityPatchCheck"" value=""-1"" type=""4"" />
<attribute id=""MaxDurabilityPatchCheck"" value=""{maxDurabilityPatchCheck}"" type=""4"" />
</node>";
                doc.LoadXml(baseNode);


                return doc;
            }
        }

        public class GenerationNode
        {
            private string _random;

            /// <summary>
            /// Xml node name: Item base
            /// </summary>
            public string Base { get; set; }

            /// <summary>
            /// Xml node name: Random seed, seems like can be safely set to any arbitary value
            /// </summary>
            public string Random
            {
                get => _random;
                set
                {
                    if (!XmlUtilities.IsLong(value))
                        throw new XmlValidationException("Random", value);
                    _random = value;
                }
            }

            /// <summary>
            /// Xml node name: Modifiers generated on the item
            /// </summary>
            public List<string> Boosts { get; set; }

            public GenerationNode() { }

            public GenerationNode(string baseStats, string random)
            {
                Base = baseStats;
                Random = random;
            }

            /// <summary>
            /// Create a deep copy of the object
            /// </summary>
            /// <returns></returns>
            public GenerationNode DeepClone()
            {
                if (!(MemberwiseClone() is GenerationNode stats)) return null;

                stats.Boosts = Boosts?.ToList() ?? new List<string>();
                return stats;

            }
        }

        public class StatsNode
        {
            private string _durability;
            private string _durabilityCounter;
            private string _repairDurabilityPenalty;
            private string _level;
            private string _charges;

            /// <summary>
            /// Xml node name: Current durability of the item
            /// </summary>
            public string Durability
            {
                get => _durability;
                set
                {
                    if (!XmlUtilities.IsInt(value))
                        throw new XmlValidationException("Durability", value);
                    _durability = value;
                }
            }

            /// <summary>
            /// Xml node name: Not sure what this does. Supposedly, this indicates how many times left for this item to be usable after repare
            /// </summary>
            public string DurabilityCounter
            {
                get => _durabilityCounter;
                set
                {
                    if (!XmlUtilities.IsInt(value))
                        throw new XmlValidationException("DurabilityCounter", value);
                    _durabilityCounter = value;
                }
            }

            /// <summary>
            /// Xml node name: Penalty to the item max durability caused by repair
            /// </summary>
            public string RepairDurabilityPenalty
            {
                get => _repairDurabilityPenalty;
                set
                {
                    if (!XmlUtilities.IsLong(value))
                        throw new XmlValidationException("RepairDurabilityPenalty", value);
                    _repairDurabilityPenalty = value;
                }
            }

            /// <summary>
            /// Xml node name: Item level.
            /// </summary>
            public string Level
            {
                get => _level;
                set
                {
                    if (!XmlUtilities.IsUint(value))
                        throw new XmlValidationException("Level", value);
                    _level = value;
                }
            }

            /// <summary>
            /// Xml node name: Not sure what this does. A signed integer, can be negative, can be very large, can be very small.
            /// </summary>
            public string Charges
            {
                get => _charges;
                set
                {
                    if (!XmlUtilities.IsLong(value))
                        throw new XmlValidationException("Charges", value);
                    _charges = value;
                }
            }

            /// <summary>
            /// Xml node name: Not sure what this does. Most items have a boost called HasReflect.
            /// </summary>
            public Dictionary<string, string> PermanentBoost { get; set; }

            /// <summary>
            /// Create a deep copy of the object
            /// </summary>
            /// <returns></returns>
            public StatsNode DeepClone()
            {
                if (!(MemberwiseClone() is StatsNode stats)) return null;

                stats.PermanentBoost = PermanentBoost != null
                    ? new Dictionary<string, string>(PermanentBoost)
                    : new Dictionary<string, string>();
                return stats;

            }
        }
        #endregion

    }

    /// <summary>
    /// Changes made to an item
    /// </summary>
    public class ItemChange
    {
        public Item Item { get; }
        public ItemTemplate ItemTemplate { get; }
        public ChangeType ChangeType { get;}

        public ItemChange() { }

        public ItemChange(Item item, ChangeType changeType)
        {
            Item = item.DeepClone();
            ChangeType = changeType;
        }

        public ItemChange(ItemTemplate item, ChangeType changeType)
        {
            ItemTemplate = item.DeepClone();
            ChangeType = changeType;
        }



    }

    public class ItemTemplate : INotifyPropertyChanged
    {
        protected void OnPropertyChanged(string name)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        public string Name { get; set; }
        public string Stats { get; set; }
        public string Description { get; set; }
        public string TemplateKey { get; set; }
        public string MaxStack { get; set; }
        public ItemSortType ItemSort { get; set; }
        public Item.ItemRarityType ItemRarity { get; set; }
        //public int Amount { get; set; }

        private int _amount;

        public event PropertyChangedEventHandler PropertyChanged;

        public int Amount
        {
            get => _amount;
            set
            {
                if (!int.TryParse(MaxStack, out int max))
                    _amount = 1;
                else if (value == _amount)
                    return;
                else
                    _amount = Math.Min(Math.Max(value, 1), max);
                
                // optionally notify UI
                OnPropertyChanged(nameof(Amount));
            }
        }

        public ItemTemplate(string name, string description, string TemplateKey, string maxStack, string stats) {
            this.Name = name;
            this.Description = description;
            this.TemplateKey = TemplateKey;
            this.MaxStack = maxStack;
            this.Stats = stats;
            this.Amount = 0;
        }

        public ItemTemplate(string name, string description, string TemplateKey, string maxStack, string stats, int amount)
        {
            this.Name = name;
            this.Description = description;
            this.TemplateKey = TemplateKey;
            this.MaxStack = maxStack;
            this.Stats = stats;
            this.Amount = amount;
        }

        public ItemTemplate DeepClone() {
            try
            {
                var item = (ItemTemplate)MemberwiseClone();
                return item;
            }

            catch (NullReferenceException ex)

            {
                throw new ObjectNullException(ex, "Cannot clone item, because one or more list/dictionary object is null.", this);
            }

            

        }

    }

    public class ItemParserException : Exception
    {
        public ItemParserException() { }

        public ItemParserException(Exception inner, XmlNode node) : 
            base($"Item XML:\n\n{XmlUtilities.BeautifyXml(node)}\n\n", inner)
        { }
    }
}