# Custom crafting recipes

Define crafting recipes in `.cct` files (the Craft Table item in VS); the loader reads them at startup and installs them into the vanilla recipe table. Recipes can be added to all four vanilla kinds of tables: cooking, alchemy, aroma and Actihol.
Recipes can only be added; vanilla recipes cannot be changed.

## Writing

Create a Craft Table in VS; the generated class has the `[CLCraftTable]` attribute and a `public static string Xml` whose value is the original text of the `.cct`.
What follows is the format of the `.cct` itself.

### File

The root element is `<CraftTable>`, with a single attribute:

| Attribute | Values | Default | Description |
|---|---|---|---|
| `Format` | `1` | `1` | Format version. Any other value is an error. |

The root element can only contain `<Recipe>`, and a file can have any number of them.

### Recipe

| Attribute | Values | Default | Description |
|---|---|---|---|
| `Id` | Letters, digits and `_` | Required | Recipe Id, unique within the mod. |
| `Kind` | `Cook`, `Alchemy`, `Aroma`, `Actihol` | `Cook` | The table: cooking, alchemy cauldron, aroma, Actihol drinks. |
| `Unlock` | `Start`, `Book` | `Book` | How it is learned; see "Learning" below. |
| `BookPrice` | Integer, 0 or more | `140` | Price of the recipe book. |
| `Cost` | Integer, 0 or more | `1` | Vanilla cost. |
| `AfterPrice` | Integer, 0 or more | `20` | Vanilla after_price. |
| `CostReduceRatio` | Number, greater than 0 | `1` | Vanilla cost_reduce_ratio. |
| `Stockable` | Integer, 1 or more | `1` | Most servings made at once (vanilla stockable). |
| `DoNotRot` | `true`, `false` | `false` | Does not spoil. |
| `IsWater` | `true`, `false` | `false` | A drink. The loader treats it like vanilla: `CostReduceRatio` is multiplied by 1.35, the icon becomes a drink icon, and it can be drunk in battle. |
| `EdibleInBattle` | `true`, `false` | `false` | Can be used in battle. |
| `Title` | Text or `&&key` | None | Recipe name; see "Text" below. |
| `Description` | Text or `&&key` | None | Recipe description. |

Child elements:

- `<Result Item="item" Count="2" />`: only for `Kind="Alchemy"`, where it is required. The item made and how many (`Count` defaults to 1, at least 1). The item is written like the `Item` of `<Ingredient>`: the vanilla key for vanilla items, the Id for mod items.
- `<Ingredient>`: a regular ingredient; every one is needed.
- `<Choice>`: pick one group: several `<Ingredient>` elements, any one of which is enough.

Wherever they are written, regular ingredients are placed before all `<Choice>` groups when loaded, matching how vanilla reads them.

### Ingredient

Each `<Ingredient>` must have exactly one of these four attributes, saying what it refers to:

| Attribute | Refers to | Example |
|---|---|---|
| `Item` | A specific item. For vanilla items, the vanilla key; for mod items, the Id from its `.citem` (such as `mymod.berry`), not a vanilla key | `Item="mtr_wheat"` or `Item="mymod.berry"` |
| `Category` | Ingredient category (vanilla `RPI_CATEG`); join several with `\|`, any one matches | `Category="VEGI\|FRUIT"` |
| `ItemCategory` | Item category (vanilla `NelItem.CATEG`); join several with `\|`, all must match | `ItemCategory="TOOL\|FOOD"` |
| `Recipe` | What another recipe makes; see below | `Recipe="pie"` |

Other attributes:

| Attribute | Values | Default | Description |
|---|---|---|---|
| `Need` | Integer, 0 or more | `1` | How many must go in. |
| `Extra` | Integer, 0 or more | `0` | How many more can go in at most. `Need` and `Extra` cannot both be 0. |
| `NoOverfillPenalty` | `true`, `false` | `false` | Extra ones do not weaken the effect (the leftover count is written as `+n` in vanilla data). |
| `Influence` | Number, 0 or more | `1` | Influence, a percentage written like vanilla data (`100` is the full effect, `60` is 60%); vanilla cooking ingredient rows all set it, alchemy ingredient rows never do (they use the default). |
| `Grade` | 0 to 4 | `0` | Minimum grade of the ingredient. |
| `NameRule` | Integer, -1 or more | Automatic (vanilla -2) | Naming rule number for the dish name. `-1` means it takes no part in naming; 0 and up are specific groups. |

Category names (vanilla `RPI_CATEG`): `WHEAT VEGI MEAT FISH FRUIT MUSH EGG WATER FROMNOEL FLOWER SEASONING HERB OTHER CRAFTMATERIAL JEWEL ENEMY CUSHION BEAN MILK`.

Item category names (vanilla `NelItem.CATEG`): `INDIVIDUAL_GRADE CURE_HP CURE_MP CURE_EP MTR FOR_FISHING WATER CURE_MP_CRACK SER_APPLY SER_CURE FRUIT FOOD DUST ANC TOOL SPECIAL SPECIAL_USE ENHANCER BOMB BOTTLE`.

A misspelled category name, an item key that does not exist, or a recipe that does not exist all keep that recipe from being installed; see "Install failures" below.

### Minimal complete example

```xml
<?xml version="1.0" encoding="utf-8"?>
<CraftTable Format="1">
  <Recipe Id="apple_pie" Kind="Cook" Unlock="Start" Title="Apple pie" Description="A pie made of apples.">
    <Ingredient Category="WHEAT" Need="2" />
    <Ingredient Item="mtr_lettuce" Need="3" Extra="2" />
    <Choice>
      <Ingredient Category="SEASONING" />
      <Ingredient Item="mtr_jelly0" />
    </Choice>
  </Recipe>
  <Recipe Id="healing_potion" Kind="Alchemy" Unlock="Book" BookPrice="300">
    <Result Item="mymod.potion" Count="2" />
    <Ingredient Item="mtr_water0" Need="2" />
    <Ingredient ItemCategory="CURE_HP" />
  </Recipe>
</CraftTable>
```

### The four tables

| Kind | Table | What it makes | `Result` | `Title` |
|---|---|---|---|---|
| `Cook` | Cooking | A dish whose name and effects depend on the ingredients | Not allowed | Recommended; without it the game shows the text key |
| `Alchemy` | Alchemy cauldron | A fixed item | Required | Not used; the result item's name is shown |
| `Aroma` | Aroma | An aroma whose name depends on the ingredients | Not allowed | Recommended |
| `Actihol` | Actihol drinks | A drink whose name depends on the ingredients | Not allowed | Recommended |

## Runtime keys

A recipe's key in the game is built from the mod Id and the recipe Id (`CctDocument.RuntimeKey`):

1. Characters in the mod Id other than `A-Z a-z 0-9 _` are replaced with `_`;
2. `__` is appended;
3. The recipe Id is appended.

Example: mod Id `my.mod-x` and recipe Id `pie` give the key `my_mod_x__pie`.

Once installed in the game, the recipe book item's key is `Recipe_` followed by this key. If the same key is already taken by vanilla or another mod, the one installed later fails.

A `Recipe` ingredient is first looked up among this mod's recipe Ids; if not found, the text is used as a key to look up a vanilla recipe or another mod's.

## Learning

In vanilla, "learned" means the recipe's recipe book is in the valuables. `Unlock` decides how it gets there:

- `Start`: each time the world is entered (new game or loaded save), if the book is not in the valuables, one is put there. No "obtained" popup is shown.
- `Book`: not given automatically. Hand out the recipe book with the `CL_RECIPE_UNLOCK` command or `CLAPI.Crafting.Unlock`; chests, shops and so on are up to the mod.

The recipe book stays in the valuables and is saved like vanilla recipe books.

## Text

`Title` and `Description` are display strings, written like `.citem` names:

- Plain text: `Title="Apple pie"`;
- `&&key` to reference the string table: `Title="&&my_pie_name"`; `key` is looked up in the game's text table, then in CradleLoader's string table (`.clang`). Text other than `&&key` is shown as is.

The text the game shows comes from vanilla `Recipe_title_<key>` and `Recipe_desc_<key>`; the loader registers `Title` and `Description` under these two keys, so vanilla recipe books and the recipe screen use them as usual.

## Install failures

In the following cases the recipe is not installed in the game; other recipes are installed as usual:

- The file is malformed, or a recipe fails validation (no Id, duplicate Id, misspelled category name, `Grade` outside 0 to 4, both `Need` and `Extra` are 0, Alchemy without `Result`, `Result` on a non-Alchemy recipe, a recipe referring to itself, etc.);
- An ingredient refers to an item or recipe that does not exist, or a category name is not recognized at load time;
- The recipe key or the recipe book item key is already taken.

A missing `Title` or `Description`, or a `<Choice>` with a single option, is only a notice and does not affect installation.

Recipes that fail to install are written to the log and listed on the game's error notice page, with the mod, the table's class name, the recipe Id and the reason. The Crafting page of the debug console also shows each recipe's install result.

If a recipe's ingredient refers to another recipe that failed to install, this one cannot be installed either.

## C# API

`CLAPI.Crafting` is the entry point, of type `CradleLoader.Crafting.CraftingAPI`:

| Member | Description |
|---|---|
| `string KeyOf(string modId, string recipeId)` | The in-game key for a mod's recipe Id. |
| `bool IsInstalled(string recipeKey)` | Whether the recipe with this key is installed in the recipe table; vanilla recipes count. |
| `bool IsUnlocked(string recipeKey)` | Whether its recipe book is in the valuables, i.e. whether it is learned. `false` before the world starts. |
| `bool Unlock(string recipeKey)` | Puts a recipe book into the valuables. Returns `false` if already learned, if the recipe does not exist, or before the world starts. |

```csharp
string key = CLAPI.Crafting.KeyOf("my.mod-x", "pie");
if (CLAPI.Crafting.IsInstalled(key) && !CLAPI.Crafting.IsUnlocked(key))
{
    CLAPI.Crafting.Unlock(key);
}
```

## Event command

`CL_RECIPE_UNLOCK <recipe key>` teaches the player a recipe, the same as `CLAPI.Crafting.Unlock`:

```
CL_RECIPE_UNLOCK my_mod__apple_pie
```

If the recipe does not exist, a warning is written to the event log.

## Debug page

The Crafting page of the debug console lists every recipe of every mod: Id, runtime key, kind, unlock mode, install result (or failure reason), and whether it is currently learned. Errors where the table itself cannot be read are also listed at the top of the page.
