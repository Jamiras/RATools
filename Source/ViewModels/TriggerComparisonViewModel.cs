using RATools.Data;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RATools.ViewModels
{
    public class TriggerComparisonViewModel : TriggerViewModel
    {
        private class Diff : RequirementGroup.Diff
        {
            public Diff(RequirementGroupViewModel leftViewModel, List<RequirementEx> leftRequirementExs,
                        RequirementGroupViewModel rightViewModel, List<RequirementEx> rightRequirementExs)
                : base(leftRequirementExs, rightRequirementExs)
            {
                Left = leftViewModel;
                Right = rightViewModel;
            }

            public new RequirementGroupViewModel Left { get; private set; }
            public new RequirementGroupViewModel Right { get; private set; }
        }

        public TriggerComparisonViewModel(TriggerViewModel trigger, TriggerViewModel compareTrigger, NumberFormat numberFormat, IDictionary<uint, CodeNote> notes)
            : base(trigger.Label, null, numberFormat, notes)
        {
            var compareTriggerGroups = new List<RequirementGroupViewModel>(compareTrigger.Groups);
            var groups = new List<RequirementGroupViewModel>();

            // Match non-alt groups by name.
            var matches = new Dictionary<RequirementGroupViewModel, Diff>();
            foreach (var triggerGroup in trigger.Groups)
            {
                if (triggerGroup.Label.StartsWith("Alt"))
                    continue;

                var compareTriggerGroup = compareTriggerGroups.FirstOrDefault(t => t.Label == triggerGroup.Label);
                if (compareTriggerGroup != null)
                {
                    var leftRequirementExs = RequirementEx.Combine(triggerGroup.Requirements.Select(r => r.Requirement));
                    var rightRequirementExs = RequirementEx.Combine(compareTriggerGroup.Requirements.Select(r => r.Requirement));
                    matches[triggerGroup] = new Diff(triggerGroup, leftRequirementExs, compareTriggerGroup, rightRequirementExs);
                    compareTriggerGroups.Remove(compareTriggerGroup);
                }
            }

            // Match alt groups. Alt group order doesn't matter.
            if (matches.Count != trigger.Groups.Count())
            {
                var leftRequirementExs = new Dictionary<RequirementGroupViewModel, List<RequirementEx>>();
                foreach (var leftGroup in trigger.Groups.Where(g => !matches.ContainsKey(g)))
                    leftRequirementExs[leftGroup] = RequirementEx.Combine(leftGroup.Requirements.Select(r => r.Requirement));

                var rightRequirementExs = new Dictionary<RequirementGroupViewModel, List<RequirementEx>>();
                foreach (var rightGroup in compareTriggerGroups)
                    rightRequirementExs[rightGroup] = RequirementEx.Combine(rightGroup.Requirements.Select(r => r.Requirement));

                var unmatchedDiffs = new Dictionary<RequirementGroupViewModel, List<Diff>>();

                // First pass: Look for exact matches (must have the same requirementex count).
                foreach (var kvp in leftRequirementExs)
                {
                    var unmatched = new List<Diff>();
                    bool matched = false;

                    var requirementExCount = kvp.Value.Count;
                    foreach (var scan in rightRequirementExs.Where(r => r.Value.Count == requirementExCount))
                    {
                        var diff = new Diff(kvp.Key, kvp.Value, scan.Key, scan.Value);
                        if (diff.Similarity == 100.0f)
                        {
                            matches[kvp.Key] = diff;
                            rightRequirementExs.Remove(scan.Key);
                            compareTriggerGroups.Remove(scan.Key);

                            foreach (var kvp2 in unmatchedDiffs)
                                kvp2.Value.RemoveAll(s => ReferenceEquals(s, diff));

                            matched = true;
                            break;
                        }
                        else
                        {
                            unmatched.Add(diff);
                        }
                    }

                    if (!matched)
                        unmatchedDiffs[kvp.Key] = unmatched;
                }

                // Second pass: Fold in anything with a differing requirementex count
                if (rightRequirementExs.Count > 0)
                {
                    foreach (var kvp in unmatchedDiffs)
                    {
                        var requirementGroup = leftRequirementExs[kvp.Key];
                        var scores = kvp.Value;

                        var requirementCount = requirementGroup.Count;
                        foreach (var scan in rightRequirementExs.Where(r => r.Value.Count != requirementCount))
                            scores.Add(new Diff(kvp.Key, requirementGroup, scan.Key, scan.Value));

                        scores.Sort((a, b) => a.Similarity.CompareTo(b.Similarity));
                    }
                }

                // Find the unmatched diff with the highest score and make the association.
                // Repeat until there are no more unmatched diffs.
                while (unmatchedDiffs.Count > 0)
                {
                    Diff bestDiff = null;
                    RequirementGroupViewModel groupForBestDiff = null;

                    foreach (var kvp in unmatchedDiffs)
                    {
                        var last = kvp.Value.LastOrDefault();
                        if (last == null)
                        {
                            bestDiff = new Diff(kvp.Key, leftRequirementExs[kvp.Key], null, null);
                            groupForBestDiff = kvp.Key;
                            break;
                        }

                        if (bestDiff == null || last.Similarity > bestDiff.Similarity)
                        {
                            bestDiff = last;
                            groupForBestDiff = kvp.Key;
                        }
                    }

                    unmatchedDiffs.Remove(groupForBestDiff);

                    if (bestDiff != null)
                    {
                        matches[groupForBestDiff] = bestDiff;

                        if (bestDiff.Right != null)
                        {
                            var minimumScore = 50.0f * Math.Min(bestDiff.Left.Requirements.Count(), bestDiff.Right.Requirements.Count());
                            var totalScore = bestDiff.Requirements.Sum(r => r.Similarity);
                            if (totalScore >= minimumScore)
                            {
                                compareTriggerGroups.Remove(bestDiff.Right);
                                rightRequirementExs.Remove(bestDiff.Right);

                                foreach (var kvp in unmatchedDiffs)
                                    kvp.Value.RemoveAll(s => ReferenceEquals(s, bestDiff));
                            }
                        }
                    }
                }
            }

            // Create the comparison view models.
            foreach (var triggerGroup in trigger.Groups)
            {
                bool isRichPresence = triggerGroup.Requirements.Any(r => r.Requirement == null);

                Diff diff;
                if (matches.TryGetValue(triggerGroup, out diff))
                {
                    if (!triggerGroup.Requirements.Any())
                        isRichPresence = diff.Requirements.Any(r => r.Left == null);
                }

                if (isRichPresence)
                {
                    // Rich presence lookup comparison
                    if (diff != null)
                    {
                        groups.Add(new RequirementGroupViewModel(triggerGroup.Label,
                            diff.Left?.Requirements.Select(r => r.Definition) ?? Enumerable.Empty<string>(),
                            diff.Right?.Requirements.Select(r => r.Definition) ?? Enumerable.Empty<string>(),
                            numberFormat, notes));
                    }
                    else
                    {
                        groups.Add(new RequirementGroupViewModel(triggerGroup.Label,
                            triggerGroup.Requirements.Select(r => r.Definition),
                            Array.Empty<string>(), numberFormat, notes));
                    }
                }
                else
                {
                    // Standard comparison
                    if (diff != null)
                    {
                        groups.Add(new RequirementGroupViewModel(triggerGroup.Label,
                            diff.Requirements, numberFormat, notes));
                    }
                    else
                    {
                        var diff2 = new RequirementGroup.Diff(RequirementEx.Combine(triggerGroup.Requirements.Select(r => r.Requirement)), null);
                        groups.Add(new RequirementGroupViewModel(triggerGroup.Label, diff2.Requirements, numberFormat, notes));
                    }
                }
            }

            // Append any compared view models that weren't used
            foreach (var compareTriggerGroup in compareTriggerGroups)
            {
                if (compareTriggerGroup.Requirements.Any(r => r.Requirement == null))
                {
                    // Rich presence lookup comparison
                    groups.Add(new RequirementGroupViewModel(compareTriggerGroup.Label, new string[0],
                        compareTriggerGroup.Requirements.Select(r => r.Definition),
                        numberFormat, notes));
                }
                else
                {
                    // Standard comparison
                    var diff2 = new RequirementGroup.Diff(null, RequirementEx.Combine(compareTriggerGroup.Requirements.Select(r => r.Requirement)));
                    groups.Add(new RequirementGroupViewModel(compareTriggerGroup.Label,
                        diff2.Requirements, numberFormat, notes));
                }
            }

            Groups = groups.ToArray();
        }
    }
}
