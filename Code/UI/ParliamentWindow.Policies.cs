using System;
using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;

namespace DiplomacyOverhaul
{
    public static partial class ParliamentWindow
    {
        static void BuildPolicies(Bill bill)
        {
            var tabs = new List<PolicyTab>();
            foreach (PolicyTab t in new[] { PolicyTab.Domestic, PolicyTab.Military, PolicyTab.Diplomacy })
            {
                if (Policies.All.Exists(p => p.tab == t && p.shown(_kingdom))) tabs.Add(t);
            }
            if (!tabs.Contains(_tab) && tabs.Count > 0) _tab = tabs[0];
            float tw = (RightW - 4f * (tabs.Count - 1)) / Mathf.Max(1, tabs.Count);
            for (int i = 0; i < tabs.Count; i++)
            {
                PolicyTab t = tabs[i];
                RectTransform tab = Button(_parent, RightX + i * (tw + 4f), Top + 23f, tw, 16f,
                    t == _tab ? "ui/tab_button_sort_selected" : "ui/tab_button_sort", () =>
                    {
                        _tab = t;
                        Refresh();
                    });
                Text(tab, LM.Get("vd_policy_tab_" + t.ToString().ToLowerInvariant()), 0f, 0f, tw, 16f, 7, Color.white, TextAnchor.MiddleCenter);
            }

            var shown = Policies.All.FindAll(p => p.tab == _tab && p.shown(_kingdom));
            float contentH = 0f;
            foreach (Policy p in shown) contentH += RowHeight(p) + 3f;
            _openSlot = null;
            RectTransform content = Scroll("scroll_policies", RightX, PolicyY, RightW, PolicyH, contentH);
            float y = 0f;
            foreach (Policy p in shown)
            {
                Policy policy = p;
                bool open = p.id == _open;
                float h = RowHeight(p);
                RectTransform slot = Sliced(content, "ui/special/windowInnerSlicedRound", 0f, y, RightW - 8f, h);
                slot.name = p.id;
                if (open) _openSlot = slot;
                RectTransform head = p.active
                    ? Button(slot, 0f, 0f, RightW - 8f, 22f, null, () =>
                    {
                        _open = _open == policy.id ? null : policy.id;
                        Refresh();
                        if (_open != null && _openSlot != null) ScrollInto(_openSlot);
                    })
                    : Box(slot, 0f, 0f, RightW - 8f, 22f);
                RectTransform icon = Icon(head, p.icon, 5f, 4f, 14f);
                if (!p.active) icon.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.4f);
                string policyName = LM.Get(p.id);
                Text(head, policyName, 23f, 0f, 90f, 22f, 7, p.active ? Ink : Muted, TextAnchor.MiddleLeft);
                int current = p.Raw(_kingdom);
                string currentName = LM.Get(p.OptionName(_kingdom, current));
                bool locked = Parliament.Locked(_kingdom, p);
                if (locked)
                {
                    float cx = 23f + Measure(policyName, 7) + 3f;
                    UiKit.Picture(head, SpriteTextureLoader.getSprite(CharterIcon), cx, 3.5f, 14f, 15f);
                    Text(head, LM.Get("vd_policy_charter"), cx + 16f, 0f, 40f, 22f, 6, Gold, TextAnchor.MiddleLeft);
                }
                float pillW = Measure(currentName, 6) + 14f;
                RectTransform pill = Sliced(head, p.active ? "ui/special/special_buttonRed" : "ui/special/special_buttonGray",
                    RightW - 30f - pillW, 4f, pillW, 14f);
                if (locked) Charter(pill);
                Text(pill, currentName, 0f, 0f, pillW, 14f, 6, p.active ? Color.white : Muted, TextAnchor.MiddleCenter);
                if (p.active) Text(head, open ? "▲" : "▼", RightW - 24f, 0f, 12f, 22f, 6, Muted, TextAnchor.MiddleCenter);
                if (open)
                {
                    int lockOption = bill != null && bill.player && bill.policy == p ? bill.option : current;
                    List<int> options = p.Choices(_kingdom);
                    (int perRow, float indent) = OptionGrid(p, options);
                    float ow = OptionWidth(perRow, indent);
                    for (int i = 0; i < options.Count; i++)
                    {
                        int o = options[i], option = o;
                        bool isCurrent = o == current;
                        float ox = indent + i % perRow * (ow + OptionGap), oy = 23f + i / perRow * OptionRowH;
                        if (!p.Unlocked(_kingdom, o))
                        {
                            LockedOption(slot, policy, option, ox, oy, ow);
                            continue;
                        }
                        RectTransform ob = Button(slot, ox, oy, ow, 15f,
                            isCurrent ? "ui/special/special_buttonRed" : "ui/special/special_buttonGray", () => Pick(policy, option));
                        ob.name = policy.OptionKey(option);
                        bool lockable = o == lockOption && p.CanPropose(_kingdom);
                        float textW = lockable ? ow - LockW - 7f : ow;
                        Text(ob, LM.Get(p.OptionName(_kingdom, o)), 0f, 0f, textW, 15f, 6, Color.white, TextAnchor.MiddleCenter);
                        if (locked && isCurrent) Charter(ob);
                        if (bill != null && bill.policy == p && bill.option == o) Frame(ob, -1.5f);
                        OptionTip(ob, policy, option);
                        if (lockable) LockButton(ob, policy, option, ow, locked && isCurrent);
                    }
                }
                y += h + 3f;
            }
        }

        static RectTransform _openSlot;

        const float OptionGap = 4f, OptionRowH = 19f;

        static float OptionWidth(int pPerRow, float pIndent) => (RightW - 8f - pIndent - 6f - OptionGap * (pPerRow - 1)) / pPerRow;

        // 档位超过 3 个时先收窄缩进，仍放不下最长档名与锁形图标则分两行
        static (int perRow, float indent) OptionGrid(Policy pPolicy, List<int> pOptions)
        {
            const float wide = 23f, narrow = 6f;
            int n = pOptions.Count;
            if (n <= 3) return (Mathf.Max(1, n), wide);
            float need = 0f;
            foreach (int o in pOptions) need = Mathf.Max(need, Measure(LM.Get(pPolicy.OptionName(_kingdom, o)), 6));
            need += LockW + 8f;
            if (OptionWidth(n, wide) >= need) return (n, wide);
            if (OptionWidth(n, narrow) >= need) return (n, narrow);
            return ((n + 1) / 2, wide);
        }

        static float RowHeight(Policy pPolicy)
        {
            if (pPolicy.id != _open) return 22f;
            List<int> options = pPolicy.Choices(_kingdom);
            int perRow = OptionGrid(pPolicy, options).perRow;
            return 42f + ((options.Count + perRow - 1) / perRow - 1) * OptionRowH;
        }

        // 未解锁的新增档压暗显示，点击转到解锁它的改革
        static void LockedOption(RectTransform pSlot, Policy pPolicy, int pOption, float pX, float pY, float pW)
        {
            int side = pOption == pPolicy.count ? Reforms.L : Reforms.R, dom = Reforms.TierDomain(pPolicy, side);
            if (dom < 0) return;
            RectTransform b = Button(pSlot, pX, pY, pW, 15f, "ui/special/special_buttonGray", () =>
            {
                Tooltip.hideTooltip();
                ReformWindow.OpenAt(_kingdom, dom, side, 3);
            });
            Text(b, LM.Get(pPolicy.OptionName(_kingdom, pOption)), 0f, 0f, pW, 15f, 6, Color.white, TextAnchor.MiddleCenter);
            b.name = pPolicy.OptionKey(pOption);
            b.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
            TierTip(b, _kingdom, pPolicy, pOption, false);
        }

        const string LockIcon = "ui/Icons/vd_lock";
        const string UnlockIcon = "ui/Icons/vd_unlock";
        const string CharterIcon = "ui/Icons/vd_charter";
        const float LockW = 9f, LockH = 9f;

        // NML 加载的贴图不含九宫格边距，按原版红底按钮的像素密度重建带边距的 Sprite。
        static Sprite _charter;
        static void Charter(RectTransform pButton)
        {
            if (_charter == null)
            {
                Sprite raw = SpriteTextureLoader.getSprite("ui/special/vd_charter_button");
                Sprite red = SpriteTextureLoader.getSprite("ui/special/special_buttonRed");
                if (raw == null || red == null) return;
                _charter = Sprite.Create(raw.texture, raw.rect, new Vector2(0.5f, 0.5f), red.pixelsPerUnit, 0, SpriteMeshType.FullRect,
                    new Vector4(8f, 8f, 8f, 7f));
            }
            Image img = pButton.GetComponent<Image>();
            img.sprite = _charter;
            img.type = Image.Type.Sliced;
        }

        static void LockIconAt(RectTransform pParent, string pSprite, float pX, float pY) =>
            UiKit.Picture(pParent, SpriteTextureLoader.getSprite(pSprite), pX, pY, LockW, LockH);

        static void LockButton(RectTransform pOption, Policy pPolicy, int pOptionIndex, float pW, bool pLocked)
        {
            bool enact = pPolicy.Raw(_kingdom) != pOptionIndex;
            RectTransform lb = Button(pOption, pW - LockW - 9f, 0f, LockW + 9f, 15f, null, () =>
            {
                if (enact) Parliament.Enact(_kingdom, new Bill { policy = pPolicy, option = pOptionIndex, player = true });
                Parliament.SetLocked(_kingdom, pPolicy, !pLocked);
                Tooltip.hideTooltip();
                Refresh();
            });
            LockIconAt(lb, pLocked ? LockIcon : UnlockIcon, 2f, (15f - LockH) / 2f);
            HoverTip(lb, () => Tooltip.show(lb.gameObject, "tip",
                new TooltipData { tip_name = pLocked ? "vd_policy_unlock" : "vd_policy_lock", tip_description = enact ? "vd_policy_lock_enact_info" : "vd_policy_lock_info" }));
        }

        // 使用自定义 HoverPointer 而非 EventTrigger，避免拦截拖拽与滚轮事件导致滚动列表失效；透明悬停区须开启 raycastTarget。
        internal static void HoverTipOn(RectTransform pTarget, Action pShow) => HoverTip(pTarget, pShow);

        static void HoverTip(RectTransform pTarget, Action pShow)
        {
            Graphic graphic = pTarget.GetComponent<Graphic>();
            if (graphic != null) graphic.raycastTarget = true;
            pTarget.gameObject.AddComponent<HoverPointer>().show = pShow;
        }

        const float VoteRowH = 11f;

        static void VoteRow(RectTransform pVotes, List<ParliamentClan> pClans, Bill pBill, VoteResult pResult, ParliamentClan pClan,
            ParliamentClan pProposer, float pIndent, float pY)
        {
            bool yes = pResult.votes.TryGetValue(pClan.Key, out bool v) && v;
            Swatch(pVotes, 6f + pIndent, pY + 3f, 5f, FactionColor(pClan.faction), 1f);
            string suffix = pClan.cadet ? " " + LM.Get("vd_parliament_cadet") : "";
            float nameW = RightW - 102f - pIndent;
            string name = UiKit.Fit(pClan.clan.name, 6, nameW - Measure(suffix, 6)) + suffix;
            Text(pVotes, name, 16f + pIndent, pY, nameW, VoteRowH, 6, Ink, TextAnchor.MiddleLeft);
            VoteCells(pVotes, pClan.seats, yes, pY);
            RectTransform hover = UiKit.Rect(pVotes, 0f, pY, RightW - 8f, VoteRowH, new Color(0f, 0f, 0f, 0f));
            HoverTip(hover, () => VoteTip(hover, pClans, pBill, pClan, pProposer, pResult));
        }

        static void VoteCells(RectTransform pParent, int pSeats, bool pYes, float pY)
        {
            Text(pParent, pSeats.ToString(), RightW - 82f, pY, 28f, VoteRowH, 6, Gold, TextAnchor.MiddleRight);
            Icon(pParent, pYes ? "ui/Icons/iconMoodHappy" : "ui/Icons/iconMoodAngry", RightW - 50f, pY + 1.5f, 8f);
            Text(pParent, LM.Get(pYes ? "vd_parliament_yes" : "vd_parliament_no"), RightW - 40f, pY, 30f, VoteRowH, 6, pYes ? YesText : NoText, TextAnchor.MiddleRight);
        }

        static void VoteTip(RectTransform pTarget, List<ParliamentClan> pClans, Bill pBill, ParliamentClan pClan, ParliamentClan pProposer, VoteResult pResult)
        {
            int current = pBill.policy.Raw(_kingdom);
            float stance = Parliament.StanceGain(_kingdom, pClan, pBill.policy, current, pBill.option);
            float stability = pClan.ruling ? -Parliament.UnrestRisk(_kingdom, pClans, pBill.policy, pBill.option) : 0f;
            float favor = Parliament.Favor(pClan, pProposer);
            var lines = new List<(string, string, string)> { WhyLine("vd_vote_why_stance", stance) };
            if (pClan.ruling) lines.Add(WhyLine("vd_vote_why_stability", stability));
            if (pProposer != null && pProposer != pClan) lines.Add(WhyLine("vd_vote_why_favor", favor));
            lines.Add(WhyLine("vd_vote_why_status_quo", -Parliament.Inertia));
            lines.Add(WhyLine("vd_vote_why_total", stance + stability + favor - Parliament.Inertia));
            Bloc bloc = Blocs.Find(pResult.blocs, pClan);
            if (bloc != null)
            {
                float sum = 0f;
                foreach (ParliamentClan m in bloc.members) sum += m.seats * (pResult.gains[pClans.IndexOf(m)] + Parliament.Favor(m, pProposer));
                lines.Add(WhyLine("vd_vote_why_bloc", sum / bloc.seats - Parliament.Inertia));
            }
            LM.AddToCurrentLocale(VoteTipName, pClan.clan.name + (pClan.cadet ? " " + LM.Get("vd_parliament_cadet") : ""));
            TipName = VoteTipName;
            TipEffects = new List<(string, string)>();
            TipLines = lines;
            TipBill = null;
            TipVote = null;
            Tooltip.show(pTarget.gameObject, "tip", new TooltipData { tip_name = VoteTipName });
        }

        const string VoteTipName = "vd_vote_why";

        static (string, string, string) WhyLine(string pKey, float pValue)
        {
            int v = Mathf.RoundToInt(pValue * 100f);
            return (pKey, v > 0 ? "+" + v : v.ToString(), v > 0 ? "#8FE07A" : v < 0 ? "#FF8F7A" : null);
        }

        static string DescriptionKey(Kingdom pKingdom, Policy pPolicy, int pOption)
        {
            string key = pPolicy.OptionKey(pOption) + "_info";
            if (Government.IsRepublic(pKingdom) && LocalizedTextManager.stringExists(key + "_republic")) key += "_republic";
            return key;
        }

        static void Pick(Policy pPolicy, int pOption)
        {
            if (!pPolicy.CanPropose(_kingdom)) return;
            Bill old = Parliament.GetBill(_kingdom);
            if (pPolicy.Raw(_kingdom) == pOption)
            {
                if (old != null && old.policy == pPolicy) Parliament.ClearBill(_kingdom);
                Refresh();
                return;
            }
            Parliament.SetLocked(_kingdom, pPolicy, false);
            Parliament.SetBill(_kingdom, new Bill { policy = pPolicy, option = pOption, player = true });
            Clan rival = old != null && !old.player ? ProposerClan(old) : null;
            if (rival != null && (old.policy != pPolicy || old.option != pOption))
                WorldTip.showNow(LM.Get("vd_parliament_replaced").Replace("$clan$", rival.name), false, "top");
            Refresh();
        }

        static Clan ProposerClan(Bill pBill)
        {
            if (pBill.proposer < 0) return null;
            Clan clan = Branches.Find(pBill.proposer)?.clan;
            return clan != null && !clan.isRekt() ? clan : null;
        }

        static string BillWhen(Bill pBill)
        {
            int years = Mathf.Max(0, Parliament.NextSession(_kingdom) - Date.getCurrentYear());
            string when = LM.Get("vd_parliament_vote_in").Replace("$years$", years.ToString());
            Clan proposer = pBill.player ? null : ProposerClan(pBill);
            return proposer != null ? LM.Get("vd_parliament_proposed_by").Replace("$clan$", proposer.name) + " · " + when : when;
        }

        static void BuildBill(List<ParliamentClan> pClans, Bill pBill, VoteResult result)
        {
            float y = BillY + 23f;
            if (pBill == null)
            {
                bool dissolved = Parliament.Dissolved(_kingdom);
                RectTransform msg = Sliced(_parent, "ui/special/windowInnerSlicedRound", RightX, y, RightW, 18f);
                string text = dissolved ? LM.Get("vd_parliament_dissolved").Replace("$years$", Parliament.ReconveneIn(_kingdom).ToString()) : LM.Get("vd_parliament_no_bill");
                Text(msg, text, 8f, 0f, RightW - 16f, 18f, 7, Color.white, TextAnchor.MiddleLeft);
                if (!dissolved) Text(_parent, LM.Get("vd_parliament_no_bill_hint"), RightX + 3f, y + 21f, RightW - 6f, 10f, 6, Muted, TextAnchor.MiddleLeft);
                return;
            }

            RectTransform title = Sliced(_parent, "ui/special/windowInnerSlicedRound", RightX, y, RightW, 18f);
            string titleText = LM.Get(pBill.policy.id) + LM.Get("vd_parliament_colon") + LM.Get(pBill.policy.OptionName(_kingdom, pBill.policy.Raw(_kingdom)))
                               + " → " + LM.Get(pBill.policy.OptionName(_kingdom, pBill.option));
            Text(title, titleText, 7f, 0f, RightW - 14f, 18f, 7, Ink, TextAnchor.MiddleLeft);
            _billWhen = Text(title, BillWhen(pBill), 7f, 0f, RightW - 14f, 18f, 6, Muted, TextAnchor.MiddleRight).GetComponent<Text>();
            y += 20f;

            RectTransform bar = Sliced(_parent, "ui/special/windowInnerSlicedRound", RightX, y, RightW, 16f);
            float inner = RightW - 6f;
            float yesW = result.Total > 0 ? inner * result.yes / result.Total : 0f;
            Rect(bar, 3f, 3f, yesW, 10f, YesBar);
            Rect(bar, 3f + yesW, 3f, inner - yesW, 10f, NoBar);
            Rect(bar, 3f + inner * Mathf.Min(1f, Parliament.Threshold(_kingdom, pBill.policy)) - 0.5f, 1f, 1f, 14f, Ink);
            Text(bar, LM.Get("vd_parliament_yes") + " " + result.yes, 7f, 0f, 80f, 16f, 6, Color.white, TextAnchor.MiddleLeft);
            Text(bar, LM.Get("vd_parliament_no") + " " + result.no, RightW - 87f, 0f, 80f, 16f, 6, Color.white, TextAnchor.MiddleRight);
            y += 18f;

            List<Unit> units = ListUnits(pClans);
            ParliamentClan proposer = Parliament.Proposer(pClans, pBill);
            int rows = 0;
            foreach (Unit u in units) rows += 1 + (u.bloc != null && _expanded.Contains(u.bloc.Key) ? u.members.Count : 0);
            float buttonsY = H - 30f;
            RectTransform votes = Scroll("scroll_votes", RightX, y, RightW, buttonsY - 3f - y, rows * VoteRowH);
            float ry = 0f;
            foreach (Unit u in units)
            {
                if (u.bloc == null)
                {
                    VoteRow(votes, pClans, pBill, result, u.members[0], proposer, 0f, ry);
                    ry += VoteRowH;
                    continue;
                }
                Bloc b = u.bloc;
                long key = b.Key;
                bool open = _expanded.Contains(key);
                bool yes = result.votes.TryGetValue(b.leader.Key, out bool v) && v;
                Color color = BlocColor(b);
                RectTransform row = Button(votes, 0f, ry, RightW - 8f, VoteRowH, null, () =>
                {
                    if (!_expanded.Remove(key)) _expanded.Add(key);
                    Refresh();
                });
                Bar(row, 7f, (VoteRowH - 9f) / 2f, color);
                string name = UiKit.Fit(Blocs.Name(b), 6, RightW - 116f);
                Text(row, name, 16f, 0f, RightW - 102f, VoteRowH, 6, color, TextAnchor.MiddleLeft);
                Text(row, open ? "▲" : "▼", 16f + Measure(name, 6) + 3f, 0f, 10f, VoteRowH, 5, Muted, TextAnchor.MiddleLeft);
                VoteCells(row, b.seats, yes, 0f);
                ry += VoteRowH;
                if (!open) continue;
                foreach (ParliamentClan m in b.members)
                {
                    VoteRow(votes, pClans, pBill, result, m, proposer, MemberIndent, ry);
                    ry += VoteRowH;
                }
            }
            y = buttonsY;

            float bw = (RightW - 50f - 8f) / 2f;
            RectTransform vote = Button(_parent, RightX, y, bw, 18f, "ui/special/special_buttonRed", () =>
            {
                Bill b = Parliament.GetBill(_kingdom);
                if (b != null) Parliament.VoteNow(_kingdom, b);
                Refresh();
            });
            Text(vote, LM.Get("vd_parliament_submit"), 0f, 0f, bw, 18f, 7, Color.white, TextAnchor.MiddleCenter);
            RectTransform force = Button(_parent, RightX + bw + 4f, y, bw, 18f, "ui/special/special_buttonGray", () =>
            {
                Bill b = Parliament.GetBill(_kingdom);
                if (b != null) Parliament.Enact(_kingdom, b);
                Refresh();
            });
            Text(force, LM.Get("vd_parliament_force"), 0f, 0f, bw, 18f, 7, Color.white, TextAnchor.MiddleCenter);
            RectTransform withdraw = Button(_parent, RightX + 2f * bw + 8f, y, 50f, 18f, "ui/special/special_buttonGray", () =>
            {
                Parliament.ClearBill(_kingdom);
                Refresh();
            });
            Text(withdraw, LM.Get("vd_parliament_withdraw"), 0f, 0f, 50f, 18f, 7, Color.white, TextAnchor.MiddleCenter);
        }
    }
}
