using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace RATools.Data
{
    /// <summary>
    /// A collection of one or more <see cref="Requirement"/>s that build into a single
    /// logical statement - all requirements but the last will be one of the following:
    /// AddAddress, AddSource, SubSource, AddHits, SubHits, AndNext, OrNext.
    /// </summary>
    public class RequirementEx
    {
        public RequirementEx()
        {
            Requirements = new List<Requirement>();
        }

        public List<Requirement> Requirements { get; private set; }

        public RequirementType Type
        {
            get
            {
                if (Requirements.Count == 0)
                    return RequirementType.None;

                return Requirements.Last().Type;
            }
        }

        public bool IsMeasured
        {
            get
            {
                if (Requirements.Count == 0)
                    return false;

                return Requirements.Last().IsMeasured;
            }
        }

        public bool IsAffectedByPauseIf
        {
            get
            {
                if (Requirements.Count == 0)
                    return false;

                switch (Requirements.Last().Type)
                {
                    case RequirementType.ResetIf:
                        // ResetIf can't fire when paused
                        return true;

                    case RequirementType.Measured:
                    case RequirementType.MeasuredPercent:
                        // Measured values don't update while paused (even non-HitCount ones)
                        return true;

                    case RequirementType.PauseIf:
                        // a PauseIf is only affected by other PauseIfs if it has a HitCount
                        return Requirements.Last().HitCount > 0;

                    default:
                        // if any clause in the complex condition chain has a HitCount, pausing will stop it from incrementing
                        return HasHitCount;
                }
            }
        }

        public bool HasHitCount
        {
            get
            {
                foreach (var requirement in Requirements)
                {
                    if (requirement.HitCount > 0)
                        return true;
                }

                return false;
            }
        }

        public bool HasRecall
        {
            get
            {
                foreach (var requirement in Requirements)
                {
                    if (requirement.HasRecall)
                        return true;
                }

                return false;
            }
        }

        public override string ToString()
        {
            if (Requirements.Count == 1)
                return Requirements[0].ToString();

            var builder = new StringBuilder();
            if (Type != RequirementType.None)
            {
                builder.Append(Type.ToString());
                builder.Append(' ');
            }

            builder.Append("Requirements: ");
            builder.Append(Requirements.Count);

            if (Requirements.Last().HitCount > 0)
                builder.AppendFormat(" ({0})", Requirements.Last().HitCount);

            return builder.ToString();
        }

        public bool? Evaluate()
        {
            if (Requirements.Count == 1)
                return Requirements[0].Evaluate();

            if (Requirements.Count == 0)
                return true;

            return null;
        }

        public bool LeftEquals(RequirementEx that)
        {
            if (Requirements.Count != that.Requirements.Count)
                return false;

            for (int i = 0; i < Requirements.Count; ++i)
            {
                var left = Requirements[i];
                var right = that.Requirements[i];
                if (left.Type != right.Type)
                    return false;

                if (left.Left != right.Left)
                    return false;

                if (i < Requirements.Count - 1 && left.IsCombining)
                {
                    if (left.Operator != right.Operator)
                        return false;

                    if (left.Right != right.Right)
                        return false;
                }
            }

            return true;
        }

        public override bool Equals(object obj)
        {
            var that = obj as RequirementEx;
            if (ReferenceEquals(that, null))
                return false;

            if (that.Requirements.Count != Requirements.Count)
                return false;

            for (int i = 0; i < Requirements.Count; i++)
            {
                if (that.Requirements[i] != Requirements[i])
                    return false;
            }

            return true;
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }

        public static bool operator ==(RequirementEx left, RequirementEx right)
        {
            if (ReferenceEquals(left, null))
                return ReferenceEquals(right, null);

            return left.Equals(right);
        }

        public static bool operator !=(RequirementEx left, RequirementEx right)
        {
            if (ReferenceEquals(left, null))
                return !ReferenceEquals(right, null);

            return !left.Equals(right);
        }

        [DebuggerDisplay("{Similarity}%: {Left} | {Right}")]
        public class Diff
        {
            public Diff(RequirementEx left, RequirementEx right)
                : this(left != null ? left.Requirements : null, right != null ? right.Requirements : null)
            {
                Left = left;
                Right = right;
            }

            protected Diff(IEnumerable<Requirement> leftRequirements, IEnumerable<Requirement> rightRequirements)
            {
                if (rightRequirements == null || !rightRequirements.Any())
                {
                    _requirements = new Requirement.Diff[leftRequirements.Count()];

                    int i = 0;
                    foreach (var requirement in leftRequirements)
                        _requirements[i++] = new Requirement.Diff(requirement, null, 0.0f);

                    Similarity = 0.0f;
                }
                else if (leftRequirements == null || !leftRequirements.Any())
                {
                    _requirements = new Requirement.Diff[rightRequirements.Count()];

                    int i = 0;
                    foreach (var requirement in rightRequirements)
                        _requirements[i++] = new Requirement.Diff(requirement, null, 0.0f);

                    Similarity = 0.0f;
                }
                else
                {
                    _requirements = BuildRequirements(leftRequirements, rightRequirements);

                    if (_requirements.Length == 1)
                        Similarity = _requirements[0].Similarity;
                    else
                        Similarity = _requirements.Average(r => r.Similarity);
                }
            }

            public RequirementEx Left { get; private set; }
            public RequirementEx Right { get; private set; }
            public float Similarity { get; private set; }

            public IEnumerable<Requirement.Diff> Requirements { get { return _requirements; } }
            private readonly Requirement.Diff[] _requirements;

            private static Requirement.Diff[] BuildRequirements(IEnumerable<Requirement> leftRequirements, IEnumerable<Requirement> rightRequirements)
            {
                if (leftRequirements.Count() == 1 && rightRequirements.Count() == 1)
                    return new[] { new Requirement.Diff(leftRequirements.First(), rightRequirements.First()) };

                var requirementDiffs = new List<Requirement.Diff>();
                var unmatchedDiffs = new Dictionary<Requirement, List<Requirement.Diff>>();

                var remaining = new List<Requirement>(rightRequirements);
                foreach (var requirement in leftRequirements)
                {
                    var scores = new List<Requirement.Diff>();

                    foreach (var scan in remaining)
                    {
                        var diff = new Requirement.Diff(requirement, scan);
                        scores.Add(diff);

                        if (diff.Similarity == 100.0f)
                            break;
                    }

                    var last = scores.Last();
                    if (last.Similarity == 100.0f)
                    {
                        requirementDiffs.Add(last);

                        remaining.Remove(last.Right);
                        if (remaining.Count == 0)
                            break;
                    }
                    else
                    {
                        scores.Sort((a, b) => a.Similarity.CompareTo(b.Similarity));
                        unmatchedDiffs[requirement] = scores;
                    }
                }

                while (unmatchedDiffs.Count > 0)
                {
                    var bestScore = 0.0f;
                    Requirement bestRequirement = null;

                    foreach (var kvp in unmatchedDiffs)
                    {
                        if (kvp.Value.Count == 0)
                        {
                            requirementDiffs.Add(new Requirement.Diff(kvp.Key, null, 0.0f));
                            unmatchedDiffs.Remove(kvp.Key);
                            bestRequirement = null;
                            break;
                        }

                        var score = kvp.Value.Last().Similarity;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestRequirement = kvp.Key;
                        }
                    }

                    if (bestRequirement != null)
                    {
                        var matchedRequirement = unmatchedDiffs[bestRequirement].Last();
                        requirementDiffs.Add(matchedRequirement);
                        remaining.Remove(matchedRequirement.Right);
                        unmatchedDiffs.Remove(bestRequirement);

                        foreach (var kvp in unmatchedDiffs)
                            kvp.Value.RemoveAll(s => ReferenceEquals(s.Right, matchedRequirement.Right));
                    }
                }

                // leftRequirements has the left items
                var result = new List<Requirement.Diff>();

                foreach (var leftRequirement in leftRequirements)
                {
                    var diff = requirementDiffs.First(r => ReferenceEquals(r.Left, leftRequirement));
                    result.AddRange(diff);
                }

                // If there's any items in right that no longer exist in left, try to place them next
                // to something that is still there.
                foreach (var rightRequirement in remaining)
                {
                    int insertAt = result.Count;
                    var iter = rightRequirements.GetEnumerator();
                    Requirement last = null;
                    while (iter.MoveNext())
                    {
                        if (ReferenceEquals(iter.Current, rightRequirement))
                        {
                            if (last != null)
                            {
                                for (int i = 0; i < result.Count; i++)
                                {
                                    if (ReferenceEquals(result[i].Right, last))
                                    {
                                        insertAt = i + 1;
                                        break;
                                    }
                                }

                                // If an item was added in the removed item slot, shift the removed item after the added item.
                                while (insertAt < result.Count && result[insertAt].Right == null)
                                    ++insertAt;
                            }
                            else if (iter.MoveNext())
                            {
                                var next = iter.Current;
                                for (int i = 0; i < result.Count; i++)
                                {
                                    if (ReferenceEquals(result[i].Right, next))
                                    {
                                        insertAt = i;
                                        break;
                                    }
                                }
                            }

                            break;
                        }

                        last = iter.Current;
                    }

                    result.Insert(insertAt, new Requirement.Diff(null, rightRequirement, 0.0f));
                }

                return result.ToArray();
            }
        }

        /// <summary>
        /// Constructs a series of <see cref="RequirementEx" />s from a series of <see cref="Requirement" />s.
        /// </summary>
        public static List<RequirementEx> Combine(IEnumerable<Requirement> requirements)
        {
            var group = new List<RequirementEx>();

            Requirement combiningRequirement = null;
            foreach (var requirement in requirements)
            {
                if (requirement == null)
                    continue;

                if (combiningRequirement != null &&
                    (combiningRequirement.Type == RequirementType.AndNext ||
                     combiningRequirement.Type == RequirementType.OrNext))
                {
                    // "A || always_false()" and "A && always_true()" are both just "A",
                    // but we need to preserve the flag and hit target from the second condition.

                    // create a copy without the hit count for evaluation
                    var newRequirement = new Requirement
                    {
                        Left = requirement.Left,
                        Operator = requirement.Operator,
                        Right = requirement.Right
                    };

                    bool redundantEvaluation = combiningRequirement.Type == RequirementType.AndNext;
                    if (newRequirement.Evaluate() == redundantEvaluation)
                    {
                        if (combiningRequirement.HitCount != 0 && requirement.HitCount != 0)
                        {
                            // if both requirements have separate hit targets, we can't combine them
                        }
                        else
                        {
                            // going to be modifying the combiningRequirement, create a copy
                            newRequirement = new Requirement
                            {
                                // use the flag from the redundant condition
                                Type = requirement.Type,

                                Left = combiningRequirement.Left,
                                Operator = combiningRequirement.Operator,
                                Right = combiningRequirement.Right
                            };

                            // one of the two conditions has a hit count of zero, so this
                            // effectively takes whichever isn't zero.
                            newRequirement.HitCount = requirement.HitCount + combiningRequirement.HitCount;

                            // replace the last requirement with the updated requirement
                            var lastGroupRequirements = group.Last().Requirements;
                            lastGroupRequirements.Remove(combiningRequirement);
                            lastGroupRequirements.Add(newRequirement);

                            // decide if the condition is still combining
                            combiningRequirement = requirement.IsCombining ? newRequirement : null;

                            continue;
                        }
                    }
                }
                else if (combiningRequirement == null || !IsAccumulated(group.Last().Requirements))
                {
                    // if this requirement is not part of an accumulator chain (AddSource/SubSource),
                    // check to see if it can be discarded.
                    switch (requirement.Type)
                    {
                        case RequirementType.AddHits:
                        case RequirementType.SubHits:
                            // an always_false() condition will never generate a hit
                            if (requirement.Evaluate() == false)
                                continue;
                            break;

                        case RequirementType.AndNext:
                            // an always_true() condition will not affect the next condition
                            if (requirement.Evaluate() == true)
                                continue;
                            break;

                        case RequirementType.OrNext:
                            // an always_false() condition will not affect the next condition
                            if (requirement.Evaluate() == false)
                                continue;
                            break;
                    }
                }

                if (combiningRequirement == null)
                    group.Add(new RequirementEx());

                group.Last().Requirements.Add(requirement);

                combiningRequirement = requirement.IsCombining ? requirement : null;
            }

            return group;
        }

        private static bool IsAccumulated(List<Requirement> requirements)
        {
            for (int i = requirements.Count - 1; i >= 0; i--)
            {
                switch (requirements[i].Type)
                {
                    // AddAddress doesn't affect accumulator, ignore it.
                    case RequirementType.AddAddress:
                        continue;

                    // These affect accumulator.
                    case RequirementType.AddSource:
                    case RequirementType.SubSource:
                    case RequirementType.Remember:
                        return true;

                    // Everything else consumes and resets the accumulator.
                    default:
                        return false;
                }
            }

            return false;
        }
    }
}
