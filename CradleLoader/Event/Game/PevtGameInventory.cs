using CradleLoader.API;
using CradleLoader.Pevt.Runtime;
using nel;

namespace CradleLoader.Event.Game
{
    /// <summary>
    /// 物品、货币、技能与魔法的游戏侧适配器：查找走 <see cref="CLAPI.Game"/>，拿到的原版对象（<c>NelItem</c>、<c>ItemStorage</c>、
    /// <c>PrSkill</c>、<c>StoreManager</c>）直接调原版；技能的获得/启用走 <see cref="CLAPI.Game.Skills"/> 的受控写入。
    /// </summary>
    internal sealed class PevtGameInventory : IPevtInventory
    {
        /// <summary>PEVT 的 <c>money</c> 指原版主货币；另外两种货币没有公开参数域，不在本层暴露。</summary>
        private const GameCurrency Money = GameCurrency.Gold;

        // ---- 物品 ----

        public bool ResolveItem(string itemId) => CLAPI.Game.Items.Find(itemId) != null;

        public int GetItemCount(string itemId)
        {
            NelItem item = CLAPI.Game.Items.Find(itemId);
            if (item == null)
                return 0;

            ItemStorage storage = RequireStorage();
            return storage.getCount(item, -1);
        }

        /// <summary>
        /// <c>delta</c> 为正走原版 <c>ItemStorage.Add</c>（放不下时是部分加入），为负走 <c>ItemStorage.Reduce</c>，为零只回读数量。
        /// 减少时数量不足一件不扣，返回值仍是回读到的真实数量，绝不返回调用方期望的结果。
        /// </summary>
        public int ChangeItem(string itemId, int delta, int grade)
        {
            NelItem item = CLAPI.Game.Items.Find(itemId);
            if (item == null)
                throw Failed($"物品 `{itemId}` 在本版本里不存在。");

            ItemStorage storage = RequireStorage();

            if (delta > 0)
            {
                if (IsValidGrade(grade))
                    storage.Add(item, delta, grade, true, true);
            }
            else if (delta < 0)
            {
                // 数量不够时一个都不扣，避免半扣；grade 为 -1 表示不分品级。
                int count = -delta;
                if ((grade == -1 || IsValidGrade(grade)) && storage.getCount(item, grade) >= count)
                    storage.Reduce(item, count, grade, true);
            }

            return storage.getCount(item, -1);
        }

        // ---- 货币 ----

        public int GetMoney() => Clamp(CLAPI.Game.Economy.GetAmount(Money));

        /// <summary>
        /// 增减主货币并回读余额。<see cref="CLAPI.Game.Economy"/> 把"付不起"当正常分支，
        /// 扣款失败时一分不扣，因此这里同样只回读真实余额而不抛异常。
        /// </summary>
        public int ChangeMoney(int delta)
        {
            if (delta > 0)
                return Clamp(CLAPI.Game.Economy.Add(Money, delta));

            if (delta < 0)
                CLAPI.Game.Economy.Spend(Money, -delta);

            return GetMoney();
        }

        // ---- 技能 ----

        public bool ResolveSkill(string skillId) => CLAPI.Game.Skills.Find(skillId) != null;

        public bool HasSkill(string skillId)
        {
            PrSkill skill = CLAPI.Game.Skills.Find(skillId);
            return skill != null && CLAPI.Game.Skills.IsObtained(skill);
        }

        /// <summary>授予或收回技能。原版把"授予"和"启用"分成两步，这里只改归属，启用状态交给 <see cref="SetSkillEnabled"/>。</summary>
        public void SetSkillOwned(string skillId, bool owned)
        {
            PrSkill skill = RequireSkill(skillId);

            bool changed = owned ? CLAPI.Game.Skills.Obtain(skill) : CLAPI.Game.Skills.Revoke(skill);
            if (!changed)
                throw Failed($"技能 `{skillId}` 的归属写入失败。");
        }

        public void SetSkillEnabled(string skillId, bool enabled)
        {
            PrSkill skill = RequireSkill(skillId);
            if (!CLAPI.Game.Skills.SetEnabled(skill, enabled))
                throw Failed($"技能 `{skillId}` 的启用状态写入失败。");
        }

        // ---- 魔法 ----

        public bool ResolveMagic(string magicId) => IsMagic(CLAPI.Game.Skills.Find(magicId));

        public bool HasMagic(string magicId)
        {
            PrSkill skill = CLAPI.Game.Skills.Find(magicId);
            return IsMagic(skill) && CLAPI.Game.Skills.IsObtained(skill);
        }

        /// <summary>魔法在原版里就是 <c>SKILL_CTG.MAGIC</c> 分类的技能，因此复用同一条授予通道。</summary>
        public void SetMagicOwned(string magicId, bool owned)
        {
            PrSkill skill = CLAPI.Game.Skills.Find(magicId);
            if (!IsMagic(skill))
                throw Failed($"`{magicId}` 不是本版本里的魔法技能。");

            bool changed = owned ? CLAPI.Game.Skills.Obtain(skill) : CLAPI.Game.Skills.Revoke(skill);
            if (!changed)
                throw Failed($"魔法 `{magicId}` 的归属写入失败。");
        }

        // ---- 商店 ----

        public bool ResolveStore(string storeId) => CLAPI.Game.Stores.Find(storeId) != null;

        public void RefreshStore(string storeId)
        {
            StoreManager store = CLAPI.Game.Stores.Find(storeId);
            if (store == null)
                throw Failed($"商店 `{storeId}` 在本版本里不存在。");

            // 与原版刷新同一做法：标记下次召唤时刷新库存，再立即重算一次。
            bool refreshed = PevtGameEntity.Try("RefreshStore", () =>
            {
                store.need_summon_flush = StoreManager.MODE.FLUSH;
                store.countItems();
                return true;
            });
            if (!refreshed)
                throw Failed($"商店 `{storeId}` 刷新失败。");
        }

        private static bool IsMagic(PrSkill skill) =>
            skill != null && (skill.category & SkillManager.SKILL_CTG.MAGIC) != 0;

        /// <summary>品级 0–4（原版 <c>NelItem.GRADE_MAX</c> 是品级个数）；越界值会被原版静默错放或写坏库存。</summary>
        private static bool IsValidGrade(int grade) => grade >= 0 && grade < NelItem.GRADE_MAX;

        private static PrSkill RequireSkill(string skillId)
        {
            PrSkill skill = CLAPI.Game.Skills.Find(skillId);
            if (skill == null)
                throw Failed($"技能 `{skillId}` 在本版本里不存在。");

            return skill;
        }

        /// <summary>主物品栏在标题画面或读档完成前为 null，那不是脚本能预期的情况，按宿主缺服务处理。</summary>
        private static ItemStorage RequireStorage()
        {
            ItemStorage storage = CLAPI.Game.Inventory.Main;
            if (storage == null)
                throw Failed("当前没有可用的主物品栏（尚未进入游戏世界或存档未读入）。");

            return storage;
        }

        /// <summary>原版货币是 <c>uint</c>，PEVT 只有 <c>int</c>；超出范围按 PEVTR2001 报，不静默截断。</summary>
        private static int Clamp(uint amount)
        {
            if (amount > int.MaxValue)
            {
                throw new PevtRoutineFailureException("PEVTR2001",
                    $"原版货币数量 {amount} 超出 PEVT `int` 范围。");
            }

            return (int)amount;
        }

        private static PevtRoutineFailureException Failed(string message) =>
            new PevtRoutineFailureException("PEVTR4001", message);
    }
}
