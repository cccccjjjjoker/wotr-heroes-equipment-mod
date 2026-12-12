using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;

namespace HeroesEquipmentMod;

internal sealed class TierDef
{
    [CompilerGenerated]
    private sealed class _003CPickAbilities_003Ed__15 : IEnumerable<string>, IEnumerable, IEnumerator<string>, IDisposable, IEnumerator
    {
        private int _003C_003E1__state;

        private string _003C_003E2__current;

        private int _003C_003El__initialThreadId;

        public TierDef _003C_003E4__this;

        private UnitEntityData unit;

        public UnitEntityData _003C_003E3__unit;

        private string _003ClastSpell_003E5__2;

        private bool _003CgroupDone_003E5__3;

        private int _003Ci_003E5__4;

        string IEnumerator<string>.Current
        {
            [DebuggerHidden]
            get
            {
                return _003C_003E2__current;
            }
        }

        object IEnumerator.Current
        {
            [DebuggerHidden]
            get
            {
                return _003C_003E2__current;
            }
        }

        [DebuggerHidden]
        public _003CPickAbilities_003Ed__15(int _003C_003E1__state)
        {
            this._003C_003E1__state = _003C_003E1__state;
            _003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
        }

        [DebuggerHidden]
        void IDisposable.Dispose()
        {
            _003ClastSpell_003E5__2 = null;
            _003C_003E1__state = -2;
        }

        private bool MoveNext()
        {
            int num = _003C_003E1__state;
            TierDef tierDef = _003C_003E4__this;
            switch (num)
            {
                default:
                    return false;
                case 0:
                    _003C_003E1__state = -1;
                    _003ClastSpell_003E5__2 = null;
                    _003CgroupDone_003E5__3 = false;
                    _003Ci_003E5__4 = 0;
                    goto IL_0159;
                case 1:
                    _003C_003E1__state = -1;
                    goto IL_0147;
                case 2:
                    {
                        _003C_003E1__state = -1;
                        goto IL_0147;
                    }
                IL_0159:
                    if (_003Ci_003E5__4 < tierDef.Abilities.Count)
                    {
                        string text = ((_003Ci_003E5__4 < tierDef.AbilityModes.Count) ? tierDef.AbilityModes[_003Ci_003E5__4] : "fixed");
                        string text2 = ((_003Ci_003E5__4 < tierDef.SpellGuids.Count) ? tierDef.SpellGuids[_003Ci_003E5__4] : null);
                        if (string.IsNullOrEmpty(text2) || text2 != _003ClastSpell_003E5__2)
                        {
                            _003ClastSpell_003E5__2 = text2;
                            _003CgroupDone_003E5__3 = false;
                        }
                        if (!_003CgroupDone_003E5__3)
                        {
                            if (!(text == "prepared"))
                            {
                                _003CgroupDone_003E5__3 = true;
                                _003C_003E2__current = tierDef.Abilities[_003Ci_003E5__4];
                                _003C_003E1__state = 2;
                                return true;
                            }
                            if (!string.IsNullOrEmpty(text2) && Spellbook.Check(unit, text2))
                            {
                                _003CgroupDone_003E5__3 = true;
                                _003C_003E2__current = tierDef.Abilities[_003Ci_003E5__4];
                                _003C_003E1__state = 1;
                                return true;
                            }
                        }
                        goto IL_0147;
                    }
                    return false;
                IL_0147:
                    _003Ci_003E5__4++;
                    goto IL_0159;
            }
        }

        bool IEnumerator.MoveNext()
        {
            //ILSpy generated this explicit interface implementation from .override directive in MoveNext
            return this.MoveNext();
        }

        [DebuggerHidden]
        void IEnumerator.Reset()
        {
            throw new NotSupportedException();
        }

        [DebuggerHidden]
        IEnumerator<string> IEnumerable<string>.GetEnumerator()
        {
            _003CPickAbilities_003Ed__15 _003CPickAbilities_003Ed__;
            if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
            {
                _003C_003E1__state = 0;
                _003CPickAbilities_003Ed__ = this;
            }
            else
            {
                _003CPickAbilities_003Ed__ = new _003CPickAbilities_003Ed__15(0)
                {
                    _003C_003E4__this = _003C_003E4__this
                };
            }
            _003CPickAbilities_003Ed__.unit = _003C_003E3__unit;
            return _003CPickAbilities_003Ed__;
        }

        [DebuggerHidden]
        IEnumerator IEnumerable.GetEnumerator()
        {
            return ((IEnumerable<string>)this).GetEnumerator();
        }
    }

    public int Stage;

    public int Level;

    public string Feature;

    public string Buff;

    public string Enchant;

    public string Resource;

    public BlueprintGuid FeatureGuid;

    public BlueprintGuid EnchantGuid;

    public readonly List<BlueprintGuid> NativeEnchantGuids = new List<BlueprintGuid>();

    public int Pool;

    public int ThunderClBonus;

    public int ThunderDiceBonus;

    public readonly List<string> Abilities = new List<string>();

    public readonly List<string> AbilityModes = new List<string>();

    public readonly List<string> SpellGuids = new List<string>();

    [IteratorStateMachine(typeof(_003CPickAbilities_003Ed__15))]
    public IEnumerable<string> PickAbilities(UnitEntityData unit)
    {
        //yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
        return new _003CPickAbilities_003Ed__15(-2)
        {
            _003C_003E4__this = this,
            _003C_003E3__unit = unit
        };
    }
}
