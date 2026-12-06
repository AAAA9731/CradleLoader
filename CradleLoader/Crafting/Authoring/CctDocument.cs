// 编辑器和加载器共用这份代码。这里关闭可空注解，可能为 null 的返回值在 summary 里写明。
#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace CradleLoader.Crafting.Authoring
{
    /// <summary>配方属于哪种台子，对应原版 <c>RCP.RP_CATEG</c>。</summary>
    public enum CctRecipeKind
    {
        /// <summary>料理（COOK）：做出来的是"菜"，名字和效果由材料决定。</summary>
        Cook,
        /// <summary>炼金釜（ALCHEMY）：做出固定的物品，必须写 <see cref="CctRecipe.ResultItem"/>。</summary>
        Alchemy,
        /// <summary>香氛（原版拼作 ALOMA）。</summary>
        Aroma,
        /// <summary>Actihol 饮品（ACTIHOL）。</summary>
        Actihol,
    }

    /// <summary>玩家怎么学会这条配方。原版的"学会"就是贵重品栏里有这条配方的配方书。</summary>
    public enum CctUnlock
    {
        /// <summary>进世界时自动把配方书放进贵重品栏。</summary>
        Start,
        /// <summary>要拿到配方书（事件命令、C# API、宝箱奖品等）。</summary>
        Book,
    }

    /// <summary>材料指向什么。</summary>
    public enum CctTargetKind
    {
        /// <summary>具体物品的 key（原版或任何模组的）。</summary>
        Item,
        /// <summary>食材类别（原版 <c>RCP.RPI_CATEG</c>），可以用 <c>|</c> 连几个，满足其一即可，如 <c>VEGI|FRUIT</c>。</summary>
        Category,
        /// <summary>物品分类（原版 <c>NelItem.CATEG</c>），用 <c>|</c> 连的要全部满足，如 <c>TOOL|FOOD</c> 表示厨具。</summary>
        ItemCategory,
        /// <summary>另一条配方做出的东西。先找本模组的配方 Id，找不到再按原版配方 key（或别的模组配方的运行时 key）找。</summary>
        Recipe,
    }

    public enum CctSeverity
    {
        Error,
        Warning,
    }

    /// <summary>
    /// .cct：一张合成配方表，一个文件可以有多条配方。编辑器存盘、生成器和游戏读取共用这份代码。
    /// 字段和原版 <c>Data/recipe</c> 一一对应；没写的可选值用原版的默认值（属性为 null 时）。
    /// 第一版只能加新配方，不能改原版的。
    /// </summary>
    public sealed class CctDocument
    {
        public const int CurrentFormat = 1;
        public const string Extension = ".cct";
        public const string RootName = "CraftTable";

        /// <summary>材料等级的上限（原版物品等级 0 到 4）。</summary>
        public const int MaxGrade = 4;

        public int Format { get; set; } = CurrentFormat;
        public List<CctRecipe> Recipes { get; } = new List<CctRecipe>();

        static readonly Regex IdPattern = new Regex(@"^[A-Za-z0-9_]+$", RegexOptions.CultureInvariant);

        /// <summary>
        /// 游戏里用的配方 key：模组 Id 里 <c>[A-Za-z0-9_]</c> 以外的字符换成 <c>_</c>，再接 <c>__</c> 和配方 Id。
        /// 原版把配方 key 拼进配方书物品 key（<c>Recipe_</c> + key）和文本 key（<c>Recipe_title_</c> + key），存档也按它存，所以只用单词字符。
        /// </summary>
        public static string RuntimeKey(string modId, string recipeId)
        {
            string prefix = Regex.Replace(modId ?? "", @"[^A-Za-z0-9_]", "_");
            return prefix + "__" + recipeId;
        }

        public static bool IsValidId(string id) => !string.IsNullOrEmpty(id) && IdPattern.IsMatch(id);

        public static CctDocument Parse(string xml, string sourceName = Extension)
        {
            if (string.IsNullOrWhiteSpace(xml)) throw new CctFormatException(sourceName + " is empty.");
            XDocument xdoc;
            try
            {
                xdoc = XDocument.Parse(xml, LoadOptions.SetLineInfo);
            }
            catch (XmlException ex)
            {
                throw new CctFormatException(sourceName + ": " + ex.Message, ex);
            }

            XElement root = xdoc.Root;
            if (root == null || root.Name.LocalName != RootName)
                throw new CctFormatException(sourceName + ": the root element must be <" + RootName + ">.");

            var reader = new Reader(sourceName);
            reader.OnlyAttributes(root, "Format");
            var document = new CctDocument { Format = reader.Int(root, "Format") ?? CurrentFormat };
            if (document.Format != CurrentFormat)
                throw new CctFormatException(sourceName + ": unsupported .cct format " + document.Format + "; expected " + CurrentFormat + ".");

            foreach (XElement node in root.Elements())
            {
                if (node.Name.LocalName != "Recipe") throw reader.Error(node, "unknown element <" + node.Name.LocalName + ">");
                document.Recipes.Add(reader.Recipe(node));
            }
            return document;
        }

        /// <summary>写成 XML。材料总是先写普通材料、再写"任选一组"，和原版的读法一致（<c>%RECIPE_OR</c> 之后全是任选组）。</summary>
        public string ToXml()
        {
            var root = new XElement(RootName, new XAttribute("Format", Format));
            foreach (CctRecipe recipe in Recipes)
            {
                var element = new XElement("Recipe",
                    new XAttribute("Id", recipe.Id ?? ""),
                    new XAttribute("Kind", recipe.Kind),
                    new XAttribute("Unlock", recipe.Unlock));
                AddOptional(element, "BookPrice", recipe.BookPrice);
                AddOptional(element, "Cost", recipe.Cost);
                AddOptional(element, "AfterPrice", recipe.AfterPrice);
                AddOptional(element, "CostReduceRatio", recipe.CostReduceRatio);
                AddOptional(element, "Stockable", recipe.Stockable);
                if (recipe.DoNotRot) element.Add(new XAttribute("DoNotRot", "true"));
                if (recipe.IsWater) element.Add(new XAttribute("IsWater", "true"));
                if (recipe.EdibleInBattle) element.Add(new XAttribute("EdibleInBattle", "true"));
                if (!string.IsNullOrEmpty(recipe.Title)) element.Add(new XAttribute("Title", recipe.Title));
                if (!string.IsNullOrEmpty(recipe.Description)) element.Add(new XAttribute("Description", recipe.Description));

                if (!string.IsNullOrEmpty(recipe.ResultItem))
                {
                    var result = new XElement("Result", new XAttribute("Item", recipe.ResultItem));
                    if (recipe.ResultCount != 1) result.Add(new XAttribute("Count", recipe.ResultCount.ToString(CultureInfo.InvariantCulture)));
                    element.Add(result);
                }
                foreach (CctIngredient ingredient in recipe.Ingredients) element.Add(IngredientXml(ingredient));
                foreach (CctChoice choice in recipe.Choices)
                    element.Add(new XElement("Choice", choice.Options.Select(IngredientXml)));
                root.Add(element);
            }
            return new XDocument(new XDeclaration("1.0", "utf-8", null), root).Declaration + "\n" + root + "\n";
        }

        static XElement IngredientXml(CctIngredient ingredient)
        {
            var element = new XElement("Ingredient", new XAttribute(ingredient.TargetKind.ToString(), ingredient.Target ?? ""));
            if (ingredient.Need != 1) element.Add(new XAttribute("Need", ingredient.Need.ToString(CultureInfo.InvariantCulture)));
            if (ingredient.Extra != 0) element.Add(new XAttribute("Extra", ingredient.Extra.ToString(CultureInfo.InvariantCulture)));
            if (ingredient.NoOverfillPenalty) element.Add(new XAttribute("NoOverfillPenalty", "true"));
            AddOptional(element, "Influence", ingredient.Influence);
            if (ingredient.Grade != 0) element.Add(new XAttribute("Grade", ingredient.Grade.ToString(CultureInfo.InvariantCulture)));
            AddOptional(element, "NameRule", ingredient.NameRule);
            return element;
        }

        static void AddOptional(XElement element, string name, int? value)
        {
            if (value.HasValue) element.Add(new XAttribute(name, value.Value.ToString(CultureInfo.InvariantCulture)));
        }

        static void AddOptional(XElement element, string name, float? value)
        {
            if (value.HasValue) element.Add(new XAttribute(name, value.Value.ToString("R", CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// 只看这一份文件能查出的问题（Id、必填项、取值范围、类别名）。物品和配方引用是否存在要等游戏里的物品表和配方表，由加载器在安装时查；
        /// 同一个模组几份 .cct 之间 Id 是否重复，由生成器（看整个项目）和加载器查。
        /// </summary>
        public List<CctDiagnostic> Validate()
        {
            var diagnostics = new List<CctDiagnostic>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Recipes.Count; i++)
            {
                CctRecipe recipe = Recipes[i];
                string who = string.IsNullOrEmpty(recipe.Id) ? "recipe #" + (i + 1) : recipe.Id;
                void Error(string message) => diagnostics.Add(new CctDiagnostic(CctSeverity.Error, recipe.Id, who + ": " + message));
                void Warning(string message) => diagnostics.Add(new CctDiagnostic(CctSeverity.Warning, recipe.Id, who + ": " + message));

                if (string.IsNullOrEmpty(recipe.Id)) Error("Id is empty.");
                else if (!IsValidId(recipe.Id)) Error("Id may only contain letters, digits and '_'.");
                else if (!seen.Add(recipe.Id)) Error("Id is used by another recipe in this file.");

                if (recipe.Kind == CctRecipeKind.Alchemy)
                {
                    if (string.IsNullOrEmpty(recipe.ResultItem)) Error("an Alchemy recipe needs a Result item.");
                    if (!string.IsNullOrEmpty(recipe.Title)) Warning("Title is ignored for Alchemy recipes; the game shows the result item's name.");
                }
                else
                {
                    if (!string.IsNullOrEmpty(recipe.ResultItem)) Error("only Alchemy recipes have a Result; " + recipe.Kind + " recipes make a dish from their ingredients.");
                    if (string.IsNullOrEmpty(recipe.Title)) Warning("no Title; the game will show the missing text key as the name.");
                }
                if (!string.IsNullOrEmpty(recipe.ResultItem) && !IsKey(recipe.ResultItem)) Error("Result item '" + recipe.ResultItem + "' cannot contain spaces.");
                if (recipe.ResultCount < 1) Error("Result Count must be at least 1.");

                if (recipe.BookPrice < 0) Error("BookPrice cannot be negative.");
                if (recipe.Cost < 0) Error("Cost cannot be negative.");
                if (recipe.AfterPrice < 0) Error("AfterPrice cannot be negative.");
                if (recipe.Stockable < 1) Error("Stockable must be at least 1.");
                if (recipe.CostReduceRatio <= 0 || (recipe.CostReduceRatio.HasValue && float.IsNaN(recipe.CostReduceRatio.Value)))
                    Error("CostReduceRatio must be greater than 0.");

                if (recipe.Ingredients.Count == 0 && recipe.Choices.Count == 0) Error("the recipe has no ingredients.");
                foreach (CctIngredient ingredient in recipe.Ingredients) CheckIngredient(ingredient, recipe, Error);
                for (int c = 0; c < recipe.Choices.Count; c++)
                {
                    CctChoice choice = recipe.Choices[c];
                    if (choice.Options.Count == 0) Error("choice group #" + (c + 1) + " is empty.");
                    else if (choice.Options.Count == 1) Warning("choice group #" + (c + 1) + " has only one option; it works like a normal ingredient.");
                    foreach (CctIngredient ingredient in choice.Options) CheckIngredient(ingredient, recipe, Error);
                }
            }
            return diagnostics;
        }

        static void CheckIngredient(CctIngredient ingredient, CctRecipe recipe, Action<string> error)
        {
            string target = ingredient.Target ?? "";
            string what = "ingredient " + ingredient.TargetKind + "='" + target + "'";
            switch (ingredient.TargetKind)
            {
                case CctTargetKind.Item:
                    if (!IsKey(target)) error(what + ": the item key is empty or contains spaces.");
                    break;
                case CctTargetKind.Recipe:
                    if (!IsKey(target)) error(what + ": the recipe key is empty or contains spaces.");
                    else if (target == recipe.Id) error(what + ": a recipe cannot use itself.");
                    break;
                case CctTargetKind.Category:
                    foreach (string bad in CctCategories.Unknown(target, CctCategories.RecipeCategories))
                        error(what + ": unknown category '" + bad + "'. Known: " + string.Join(", ", CctCategories.RecipeCategories) + ".");
                    break;
                case CctTargetKind.ItemCategory:
                    foreach (string bad in CctCategories.Unknown(target, CctCategories.ItemCategories))
                        error(what + ": unknown item category '" + bad + "'. Known: " + string.Join(", ", CctCategories.ItemCategories) + ".");
                    break;
            }
            if (ingredient.Need < 0) error(what + ": Need cannot be negative.");
            if (ingredient.Extra < 0) error(what + ": Extra cannot be negative.");
            if (ingredient.Need == 0 && ingredient.Extra == 0) error(what + ": Need and Extra are both 0, so it can never be used.");
            if (ingredient.Grade < 0 || ingredient.Grade > MaxGrade) error(what + ": Grade must be between 0 and " + MaxGrade + ".");
            if (ingredient.Influence < 0 || (ingredient.Influence.HasValue && float.IsNaN(ingredient.Influence.Value)))
                error(what + ": Influence cannot be negative.");
            if (ingredient.NameRule < -1) error(what + ": NameRule must be -1 (not used), 0 or more; leave it empty to number it automatically.");
        }

        static bool IsKey(string value) => !string.IsNullOrEmpty(value) && !value.Any(char.IsWhiteSpace);

        /// <summary>按属性读，带行号报错。未知的元素和属性一律报错，免得拼错的属性被悄悄忽略。</summary>
        sealed class Reader
        {
            readonly string source;

            internal Reader(string source) => this.source = source;

            internal CctFormatException Error(XObject node, string message)
            {
                var line = (IXmlLineInfo)node;
                string where = line.HasLineInfo() ? "(" + line.LineNumber + ")" : "";
                return new CctFormatException(source + where + ": " + message + ".");
            }

            internal void OnlyAttributes(XElement element, params string[] names)
            {
                foreach (XAttribute attribute in element.Attributes())
                {
                    if (attribute.IsNamespaceDeclaration) continue;
                    if (Array.IndexOf(names, attribute.Name.LocalName) < 0)
                        throw Error(attribute, "<" + element.Name.LocalName + "> has no attribute '" + attribute.Name.LocalName + "'");
                }
            }

            internal CctRecipe Recipe(XElement node)
            {
                OnlyAttributes(node, "Id", "Kind", "Unlock", "BookPrice", "Cost", "AfterPrice", "CostReduceRatio", "Stockable",
                    "DoNotRot", "IsWater", "EdibleInBattle", "Title", "Description");
                var recipe = new CctRecipe
                {
                    Id = (string)node.Attribute("Id") ?? "",
                    Kind = Enum<CctRecipeKind>(node, "Kind") ?? CctRecipeKind.Cook,
                    Unlock = Enum<CctUnlock>(node, "Unlock") ?? CctUnlock.Book,
                    BookPrice = Int(node, "BookPrice"),
                    Cost = Int(node, "Cost"),
                    AfterPrice = Int(node, "AfterPrice"),
                    CostReduceRatio = Float(node, "CostReduceRatio"),
                    Stockable = Int(node, "Stockable"),
                    DoNotRot = Bool(node, "DoNotRot"),
                    IsWater = Bool(node, "IsWater"),
                    EdibleInBattle = Bool(node, "EdibleInBattle"),
                    Title = NullIfEmpty((string)node.Attribute("Title")),
                    Description = NullIfEmpty((string)node.Attribute("Description")),
                };

                bool hasResult = false;
                foreach (XElement child in node.Elements())
                {
                    switch (child.Name.LocalName)
                    {
                        case "Result":
                            if (hasResult) throw Error(child, "a recipe can have only one <Result>");
                            hasResult = true;
                            OnlyAttributes(child, "Item", "Count");
                            recipe.ResultItem = NullIfEmpty((string)child.Attribute("Item"));
                            recipe.ResultCount = Int(child, "Count") ?? 1;
                            break;
                        case "Ingredient":
                            recipe.Ingredients.Add(Ingredient(child));
                            break;
                        case "Choice":
                            OnlyAttributes(child);
                            var choice = new CctChoice();
                            foreach (XElement option in child.Elements())
                            {
                                if (option.Name.LocalName != "Ingredient") throw Error(option, "<Choice> can only contain <Ingredient>");
                                choice.Options.Add(Ingredient(option));
                            }
                            recipe.Choices.Add(choice);
                            break;
                        default:
                            throw Error(child, "unknown element <" + child.Name.LocalName + "> in <Recipe>");
                    }
                }
                return recipe;
            }

            CctIngredient Ingredient(XElement node)
            {
                OnlyAttributes(node, "Item", "Category", "ItemCategory", "Recipe", "Need", "Extra", "NoOverfillPenalty", "Influence", "Grade", "NameRule");
                var targets = new[] { CctTargetKind.Item, CctTargetKind.Category, CctTargetKind.ItemCategory, CctTargetKind.Recipe }
                    .Where(kind => node.Attribute(kind.ToString()) != null).ToList();
                if (targets.Count != 1)
                    throw Error(node, "<Ingredient> needs exactly one of Item, Category, ItemCategory or Recipe");
                return new CctIngredient
                {
                    TargetKind = targets[0],
                    Target = ((string)node.Attribute(targets[0].ToString())).Trim(),
                    Need = Int(node, "Need") ?? 1,
                    Extra = Int(node, "Extra") ?? 0,
                    NoOverfillPenalty = Bool(node, "NoOverfillPenalty"),
                    Influence = Float(node, "Influence"),
                    Grade = Int(node, "Grade") ?? 0,
                    NameRule = Int(node, "NameRule"),
                };
            }

            internal int? Int(XElement element, string name)
            {
                XAttribute attribute = element.Attribute(name);
                if (attribute == null) return null;
                if (!int.TryParse(attribute.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                    throw Error(attribute, name + " must be a whole number, not '" + attribute.Value + "'");
                return value;
            }

            float? Float(XElement element, string name)
            {
                XAttribute attribute = element.Attribute(name);
                if (attribute == null) return null;
                if (!float.TryParse(attribute.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                    || float.IsNaN(value) || float.IsInfinity(value))
                    throw Error(attribute, name + " must be a number, not '" + attribute.Value + "'");
                return value;
            }

            bool Bool(XElement element, string name)
            {
                XAttribute attribute = element.Attribute(name);
                if (attribute == null) return false;
                switch (attribute.Value.Trim())
                {
                    case "true": return true;
                    case "false": return false;
                    default: throw Error(attribute, name + " must be true or false, not '" + attribute.Value + "'");
                }
            }

            T? Enum<T>(XElement element, string name) where T : struct
            {
                XAttribute attribute = element.Attribute(name);
                if (attribute == null) return null;
                string text = attribute.Value.Trim();
                // 只认名字，不认数字："3" 这种写法在 Enum.TryParse 里也能过，但换了枚举顺序就悄悄变了意思。
                if (text.Length > 0 && char.IsLetter(text[0]) && System.Enum.TryParse(text, false, out T value) && System.Enum.IsDefined(typeof(T), value))
                    return value;
                throw Error(attribute, name + " must be one of " + string.Join(", ", System.Enum.GetNames(typeof(T))) + ", not '" + attribute.Value + "'");
            }

            static string NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }

    public sealed class CctRecipe
    {
        /// <summary>配方 Id，只用字母、数字和 <c>_</c>；在同一个模组里唯一。游戏里的 key 见 <see cref="CctDocument.RuntimeKey"/>。</summary>
        public string Id { get; set; } = "";
        public CctRecipeKind Kind { get; set; } = CctRecipeKind.Cook;
        public CctUnlock Unlock { get; set; } = CctUnlock.Book;

        /// <summary>配方书的价格（原版 <c>%RECIPE_PRICE</c>）；null 为原版建配方书物品时的默认价 140。</summary>
        public int? BookPrice { get; set; }
        /// <summary>原版 <c>%COST</c>；null 为原版默认 1。</summary>
        public int? Cost { get; set; }
        /// <summary>原版 <c>%AFTER_PRICE</c>；null 为原版默认 20。</summary>
        public int? AfterPrice { get; set; }
        /// <summary>原版 <c>%COST_REDUCE_RATIO</c>；null 为原版默认 1。</summary>
        public float? CostReduceRatio { get; set; }
        /// <summary>原版 <c>%STOCKABLE</c>；null 为原版默认 1。</summary>
        public int? Stockable { get; set; }
        /// <summary>原版 <c>%DO_NOT_ROTTING</c>。</summary>
        public bool DoNotRot { get; set; }
        /// <summary>原版 <c>%IS_WATER</c>：饮品。和原版一样，CostReduceRatio 再乘 1.35、换成饮品图标、可以在战斗中喝。</summary>
        public bool IsWater { get; set; }
        /// <summary>原版 <c>%EDIBLE_IN_BATTLE</c>。</summary>
        public bool EdibleInBattle { get; set; }

        /// <summary>配方名，和 .citem 的名字一样是"显示用字符串"：直接写文字，或 <c>&amp;&amp;key</c> 引用 .clang 的文案。炼金类不用（游戏显示产出物品的名字）；null 表示没写。</summary>
        public string Title { get; set; }
        /// <summary>配方说明，写法同 <see cref="Title"/>；null 表示没写。</summary>
        public string Description { get; set; }

        /// <summary>炼金产出的物品 key（原版 <c>%COMPLETION</c>）；只有炼金类有，其它为 null。</summary>
        public string ResultItem { get; set; }
        /// <summary>一次做出几个（原版 <c>%CREATE_COUNT</c>）。</summary>
        public int ResultCount { get; set; } = 1;

        /// <summary>每样都要的材料。</summary>
        public List<CctIngredient> Ingredients { get; } = new List<CctIngredient>();
        /// <summary>"任选一组"：每组里有一样就行（原版 <c>%RECIPE_OR</c>）。原版的数据结构决定了它们排在普通材料之后。</summary>
        public List<CctChoice> Choices { get; } = new List<CctChoice>();
    }

    public sealed class CctChoice
    {
        public List<CctIngredient> Options { get; } = new List<CctIngredient>();
    }

    /// <summary>一样材料，对应原版材料行 <c>目标 必要数 余剩数 影响度 必要等级 命名规则号</c>。</summary>
    public sealed class CctIngredient
    {
        public CctTargetKind TargetKind { get; set; } = CctTargetKind.Item;
        /// <summary>物品 key、类别（<c>|</c> 连）、物品分类（<c>|</c> 连）或配方 key，看 <see cref="TargetKind"/>。</summary>
        public string Target { get; set; } = "";
        /// <summary>必须放几个。</summary>
        public int Need { get; set; } = 1;
        /// <summary>最多还能多放几个（放多了效果按比例下降，除非 <see cref="NoOverfillPenalty"/>）。</summary>
        public int Extra { get; set; }
        /// <summary>原版余剩数写成 <c>+n</c>：多放不降效果。</summary>
        public bool NoOverfillPenalty { get; set; }
        /// <summary>影响度（原版直接写百分数，如 80）；null 为原版默认 1（炼金配方的材料行都不写）。</summary>
        public float? Influence { get; set; }
        /// <summary>材料至少要几级（0 到 <see cref="CctDocument.MaxGrade"/>）。</summary>
        public int Grade { get; set; }
        /// <summary>菜名的命名规则号：null 自动编号（原版 -2），-1 不参与命名，0 起是指定的组。</summary>
        public int? NameRule { get; set; }
    }

    public sealed class CctDiagnostic
    {
        public CctDiagnostic(CctSeverity severity, string recipeId, string message)
        {
            Severity = severity;
            RecipeId = recipeId;
            Message = message;
        }

        public CctSeverity Severity { get; }
        /// <summary>出问题的配方 Id；Id 本身为空时为空串或 null。</summary>
        public string RecipeId { get; }
        public string Message { get; }

        public override string ToString() => (Severity == CctSeverity.Error ? "error: " : "warning: ") + Message;
    }

    /// <summary>原版的两套类别名（0.30i）。0.29j 少的名字由加载器在安装时报错。</summary>
    public static class CctCategories
    {
        /// <summary>食材类别，原版 <c>RCP.RPI_CATEG</c>（去掉 _MAX 等内部值）。</summary>
        public static readonly string[] RecipeCategories =
        {
            "WHEAT", "VEGI", "MEAT", "FISH", "FRUIT", "MUSH", "EGG", "WATER", "FROMNOEL", "FLOWER",
            "SEASONING", "HERB", "OTHER", "CRAFTMATERIAL", "JEWEL", "ENEMY", "CUSHION", "BEAN", "MILK",
        };

        /// <summary>物品分类，原版 <c>NelItem.CATEG</c>（去掉 OTHER，它的值是 0，写了等于没写）。</summary>
        public static readonly string[] ItemCategories =
        {
            "INDIVIDUAL_GRADE", "CURE_HP", "CURE_MP", "CURE_EP", "MTR", "FOR_FISHING", "WATER", "CURE_MP_CRACK",
            "SER_APPLY", "SER_CURE", "FRUIT", "FOOD", "DUST", "ANC", "TOOL", "SPECIAL", "SPECIAL_USE", "ENHANCER", "BOMB", "BOTTLE",
        };

        /// <summary>把 <c>A|B</c> 拆开（去空白、去空段）。</summary>
        public static string[] Split(string value)
            => (value ?? "").Split('|').Select(part => part.Trim()).Where(part => part.Length > 0).ToArray();

        /// <summary>不在 <paramref name="known"/> 里的名字；整串为空时返回一个空串，表示"什么都没写"。</summary>
        public static IEnumerable<string> Unknown(string value, string[] known)
        {
            string[] parts = Split(value);
            if (parts.Length == 0) return new[] { "" };
            return parts.Where(part => Array.IndexOf(known, part) < 0);
        }
    }

    public sealed class CctFormatException : FormatException
    {
        public CctFormatException(string message) : base(message) { }
        public CctFormatException(string message, Exception innerException) : base(message, innerException) { }
    }
}
