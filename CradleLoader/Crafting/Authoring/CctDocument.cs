// Shared by the editor and the loader. Nullable annotations are disabled here; return values that may be null are noted in the summary.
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
    /// <summary>Which table the recipe belongs to; matches the game's <c>RCP.RP_CATEG</c>.</summary>
    public enum CctRecipeKind
    {
        /// <summary>Cooking (COOK): produces a "dish" whose name and effects depend on the ingredients.</summary>
        Cook,
        /// <summary>Alchemy pot (ALCHEMY): produces a fixed item; <see cref="CctRecipe.ResultItem"/> is required.</summary>
        Alchemy,
        /// <summary>Aroma (spelled ALOMA in the game).</summary>
        Aroma,
        /// <summary>Actihol drinks (ACTIHOL).</summary>
        Actihol,
    }

    /// <summary>How the player learns the recipe. In the game, "learned" means the recipe's recipe book is in the valuables inventory.</summary>
    public enum CctUnlock
    {
        /// <summary>Puts the recipe book into the valuables inventory automatically on entering the world.</summary>
        Start,
        /// <summary>The recipe book must be obtained (event command, C# API, chest reward, etc.).</summary>
        Book,
    }

    /// <summary>What an ingredient refers to.</summary>
    public enum CctTargetKind
    {
        /// <summary>A specific item key (vanilla or any mod's).</summary>
        Item,
        /// <summary>Ingredient category (the game's <c>RCP.RPI_CATEG</c>); several can be joined with <c>|</c> and any one matches, e.g. <c>VEGI|FRUIT</c>.</summary>
        Category,
        /// <summary>Item category (the game's <c>NelItem.CATEG</c>); all names joined with <c>|</c> must match, e.g. <c>TOOL|FOOD</c> means cookware.</summary>
        ItemCategory,
        /// <summary>What another recipe produces. Looks up a recipe Id in this mod first, then a vanilla recipe key (or another mod's runtime recipe key).</summary>
        Recipe,
    }

    public enum CctSeverity
    {
        Error,
        Warning,
    }

    /// <summary>
    /// .cct: a crafting recipe table; one file can hold several recipes. Editor saving, the generator and the game's reading share this code.
    /// Fields map one-to-one to the game's <c>Data/recipe</c>; optional values left out (null properties) use vanilla defaults.
    /// The first version can only add new recipes, not change vanilla ones.
    /// </summary>
    public sealed class CctDocument
    {
        public const int CurrentFormat = 1;
        public const string Extension = ".cct";
        public const string RootName = "CraftTable";

        /// <summary>Upper bound of ingredient grade (vanilla item grades are 0 to 4).</summary>
        public const int MaxGrade = 4;

        public int Format { get; set; } = CurrentFormat;
        public List<CctRecipe> Recipes { get; } = new List<CctRecipe>();

        static readonly Regex IdPattern = new Regex(@"^[A-Za-z0-9_]+$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Recipe key used in the game: characters in the mod Id other than <c>[A-Za-z0-9_]</c> become <c>_</c>, followed by <c>__</c> and the recipe Id.
        /// The game builds the recipe book item key (<c>Recipe_</c> + key) and text keys (<c>Recipe_title_</c> + key) from the recipe key, and saves store it, so only word characters are used.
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

        /// <summary>Writes XML. Regular ingredients are always written before "pick one" groups, matching how the game reads them (everything after <c>%RECIPE_OR</c> is a pick-one group).</summary>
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
        /// Checks only problems detectable from this one file (Id, required fields, value ranges, category names). Whether item and recipe references exist depends on the game's item and recipe tables and is checked by the loader at install;
        /// duplicate Ids across a mod's .cct files are checked by the generator (which sees the whole project) and the loader.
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

        /// <summary>Reads by attribute and reports errors with line numbers. Unknown elements and attributes are always errors, so a misspelled attribute is not silently ignored.</summary>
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
                // Names only, not numbers: "3" also passes Enum.TryParse, but its meaning would silently change if the enum order changed.
                if (text.Length > 0 && char.IsLetter(text[0]) && System.Enum.TryParse(text, false, out T value) && System.Enum.IsDefined(typeof(T), value))
                    return value;
                throw Error(attribute, name + " must be one of " + string.Join(", ", System.Enum.GetNames(typeof(T))) + ", not '" + attribute.Value + "'");
            }

            static string NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }

    public sealed class CctRecipe
    {
        /// <summary>Recipe Id, using only letters, digits and <c>_</c>; unique within a mod. For the in-game key see <see cref="CctDocument.RuntimeKey"/>.</summary>
        public string Id { get; set; } = "";
        public CctRecipeKind Kind { get; set; } = CctRecipeKind.Cook;
        public CctUnlock Unlock { get; set; } = CctUnlock.Book;

        /// <summary>Recipe book price (the game's <c>%RECIPE_PRICE</c>); null means the game's default of 140 when it builds recipe book items.</summary>
        public int? BookPrice { get; set; }
        /// <summary>The game's <c>%COST</c>; null means the game's default of 1.</summary>
        public int? Cost { get; set; }
        /// <summary>The game's <c>%AFTER_PRICE</c>; null means the game's default of 20.</summary>
        public int? AfterPrice { get; set; }
        /// <summary>The game's <c>%COST_REDUCE_RATIO</c>; null means the game's default of 1.</summary>
        public float? CostReduceRatio { get; set; }
        /// <summary>The game's <c>%STOCKABLE</c>; null means the game's default of 1.</summary>
        public int? Stockable { get; set; }
        /// <summary>The game's <c>%DO_NOT_ROTTING</c>.</summary>
        public bool DoNotRot { get; set; }
        /// <summary>The game's <c>%IS_WATER</c>: a drink. As in the game, CostReduceRatio is further multiplied by 1.35, the drink icon is used, and it can be drunk in battle.</summary>
        public bool IsWater { get; set; }
        /// <summary>The game's <c>%EDIBLE_IN_BATTLE</c>.</summary>
        public bool EdibleInBattle { get; set; }

        /// <summary>Recipe name, a "display string" like .citem names: plain text, or <c>&amp;&amp;key</c> referring to a .clang string. Not used for alchemy (the game shows the product item's name); null if not set.</summary>
        public string Title { get; set; }
        /// <summary>Recipe description, written like <see cref="Title"/>; null if not set.</summary>
        public string Description { get; set; }

        /// <summary>Item key produced by alchemy (the game's <c>%COMPLETION</c>); alchemy only, null otherwise.</summary>
        public string ResultItem { get; set; }
        /// <summary>How many are made at once (the game's <c>%CREATE_COUNT</c>).</summary>
        public int ResultCount { get; set; } = 1;

        /// <summary>Ingredients that are always required.</summary>
        public List<CctIngredient> Ingredients { get; } = new List<CctIngredient>();
        /// <summary>"Pick one" groups: any one ingredient in each group will do (the game's <c>%RECIPE_OR</c>). The game's data structure places them after regular ingredients.</summary>
        public List<CctChoice> Choices { get; } = new List<CctChoice>();
    }

    public sealed class CctChoice
    {
        public List<CctIngredient> Options { get; } = new List<CctIngredient>();
    }

    /// <summary>One ingredient, matching a vanilla ingredient line <c>target required extra influence min_grade name_rule</c>.</summary>
    public sealed class CctIngredient
    {
        public CctTargetKind TargetKind { get; set; } = CctTargetKind.Item;
        /// <summary>Item key, categories (joined with <c>|</c>), item categories (joined with <c>|</c>) or recipe key, depending on <see cref="TargetKind"/>.</summary>
        public string Target { get; set; } = "";
        /// <summary>How many are required.</summary>
        public int Need { get; set; } = 1;
        /// <summary>How many more can be added at most (extra ones scale the effect down unless <see cref="NoOverfillPenalty"/>).</summary>
        public int Extra { get; set; }
        /// <summary>The game's extra count written as <c>+n</c>: adding more does not reduce the effect.</summary>
        public bool NoOverfillPenalty { get; set; }
        /// <summary>Influence (the game writes a percentage directly, e.g. 80); null means the game's default of 1 (alchemy recipe ingredient lines never set it).</summary>
        public float? Influence { get; set; }
        /// <summary>Minimum ingredient grade (0 to <see cref="CctDocument.MaxGrade"/>).</summary>
        public int Grade { get; set; }
        /// <summary>Dish naming rule number: null numbers automatically (the game's -2), -1 does not take part in naming, 0 and up are explicit groups.</summary>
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
        /// <summary>Id of the recipe with the problem; an empty string or null when the Id itself is empty.</summary>
        public string RecipeId { get; }
        public string Message { get; }

        public override string ToString() => (Severity == CctSeverity.Error ? "error: " : "warning: ") + Message;
    }

    /// <summary>The game's two sets of category names (0.30i). Names missing in 0.29j are reported by the loader at install.</summary>
    public static class CctCategories
    {
        /// <summary>Ingredient categories, the game's <c>RCP.RPI_CATEG</c> (without internal values such as _MAX).</summary>
        public static readonly string[] RecipeCategories =
        {
            "WHEAT", "VEGI", "MEAT", "FISH", "FRUIT", "MUSH", "EGG", "WATER", "FROMNOEL", "FLOWER",
            "SEASONING", "HERB", "OTHER", "CRAFTMATERIAL", "JEWEL", "ENEMY", "CUSHION", "BEAN", "MILK",
        };

        /// <summary>Item categories, the game's <c>NelItem.CATEG</c> (without OTHER, whose value is 0, so writing it means nothing).</summary>
        public static readonly string[] ItemCategories =
        {
            "INDIVIDUAL_GRADE", "CURE_HP", "CURE_MP", "CURE_EP", "MTR", "FOR_FISHING", "WATER", "CURE_MP_CRACK",
            "SER_APPLY", "SER_CURE", "FRUIT", "FOOD", "DUST", "ANC", "TOOL", "SPECIAL", "SPECIAL_USE", "ENHANCER", "BOMB", "BOTTLE",
        };

        /// <summary>Splits <c>A|B</c> (trimming whitespace and dropping empty parts).</summary>
        public static string[] Split(string value)
            => (value ?? "").Split('|').Select(part => part.Trim()).Where(part => part.Length > 0).ToArray();

        /// <summary>Names not in <paramref name="known"/>; when the whole string is empty, returns one empty string meaning "nothing written".</summary>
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
