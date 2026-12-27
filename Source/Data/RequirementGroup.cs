using Jamiras.Components;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace RATools.Data
{
    public class RequirementGroup
    {
        public RequirementGroup()
            : this(Enumerable.Empty<Requirement>())
        {
        }

        public RequirementGroup(IEnumerable<Requirement> requirements)
        {
            Requirements = requirements;
        }

        public IEnumerable<Requirement> Requirements { get; private set; }

        public override string ToString()
        {
            return Serialize(new SerializationContext { AddressWidth = 4 });
        }

        public override bool Equals(object obj)
        {
            var that = obj as RequirementGroup;
            if (that == null)
                return false;

            var thisEnumerator = Requirements.GetEnumerator();
            var thatEnumerator = that.Requirements.GetEnumerator();
            while (thisEnumerator.MoveNext())
            {
                if (!thatEnumerator.MoveNext())
                    return false;

                if (thisEnumerator.Current != thatEnumerator.Current)
                    return false;
            }

            if (thatEnumerator.MoveNext())
                return false;

            return true;
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }

        /// <summary>
        /// Determines if two <see cref="RequirementGroup"/>s are equivalent.
        /// </summary>
        public static bool operator ==(RequirementGroup left, RequirementGroup right)
        {
            if (ReferenceEquals(left, right))
                return true;
            if (left is null || right is null)
                return false;

            return left.Equals(right);
        }

        /// <summary>
        /// Determines if two <see cref="RequirementGroup"/>s are not equivalent.
        /// </summary>
        public static bool operator !=(RequirementGroup left, RequirementGroup right)
        {
            if (ReferenceEquals(left, right))
                return false;
            if (left is null || right is null)
                return true;

            return !left.Equals(right);
        }

        public class Diff
        {
            public Diff(RequirementGroup left, RequirementGroup right)
                : this(RequirementEx.Combine(left.Requirements), RequirementEx.Combine(right.Requirements))
            {
                Left = left;
                Right = right;
            }

            public Diff(List<RequirementEx> leftRequirementExs, List<RequirementEx> rightRequirementExs)
            {
                if (rightRequirementExs == null || rightRequirementExs.Count == 0)
                {
                    _requirements = Flatten(leftRequirementExs, false);
                    Similarity = 0.0f;
                }
                else if (leftRequirementExs == null || leftRequirementExs.Count == 0)
                {
                    _requirements = Flatten(rightRequirementExs, true);
                    Similarity = 0.0f;
                }
                else
                {
                    _requirements = BuildRequirements(leftRequirementExs, rightRequirementExs);

                    if (_requirements.Length == 1)
                        Similarity = _requirements[0].Similarity;
                    else
                        Similarity = _requirements.Average(r => r.Similarity);
                }
            }

            public RequirementGroup Left { get; private set; }
            public RequirementGroup Right { get; private set; }
            public float Similarity { get; private set; }

            public IEnumerable<Requirement.Diff> Requirements { get { return _requirements; } }
            private readonly Requirement.Diff[] _requirements;

            private static Requirement.Diff[] Flatten(List<RequirementEx> requirementExs, bool isRight)
            {
                var result = new List<Requirement.Diff>();
                foreach (var requirementEx in requirementExs)
                {
                    foreach(var requirement in requirementEx.Requirements)
                    {
                        if (isRight)
                            result.Add(new Requirement.Diff(null, requirement, 0.0f));
                        else
                            result.Add(new Requirement.Diff(requirement, null, 0.0f));
                    }
                }

                return result.ToArray();
            }

            private static Requirement.Diff[] BuildRequirements(List<RequirementEx> leftRequirementExs, List<RequirementEx> rightRequirementExs)
            {
                if (leftRequirementExs.Count == 1 && rightRequirementExs.Count == 1)
                {
                    var diff = new RequirementEx.Diff(leftRequirementExs.First(), rightRequirementExs.First());
                    return diff.Requirements.ToArray();
                }

                var requirementDiffs = new List<RequirementEx.Diff>();
                var unmatchedDiffs = new Dictionary<RequirementEx, List<RequirementEx.Diff>>();
                var remaining = new List<RequirementEx>(rightRequirementExs);

                // First pass: Look for exact matches (must have the same requirement count)
                foreach (var requirementEx in leftRequirementExs)
                {
                    var unmatched = new List<RequirementEx.Diff>();
                    bool matched = false;

                    var requirementCount = requirementEx.Requirements.Count;
                    foreach (var scan in remaining.Where(r => r.Requirements.Count == requirementCount))
                    {
                        var diff = new RequirementEx.Diff(requirementEx, scan);
                        if (diff.Similarity == 100.0f)
                        {
                            requirementDiffs.Add(diff);
                            remaining.Remove(scan);

                            foreach (var kvp in unmatchedDiffs)
                                kvp.Value.RemoveAll(s => ReferenceEquals(s.Right, diff.Right));

                            matched = true;
                            break;
                        }
                        else
                        {
                            unmatched.Add(diff);
                        }
                    }

                    if (!matched)
                        unmatchedDiffs[requirementEx] = unmatched;
                }

                // Second pass: Fold in anything with a differing requirement count (they cannot be an exact match)
                if (remaining.Count > 0)
                {
                    foreach (var kvp in unmatchedDiffs)
                    {
                        var requirementEx = kvp.Key;
                        var scores = kvp.Value;

                        var requirementCount = requirementEx.Requirements.Count;
                        foreach (var scan in remaining.Where(r => r.Requirements.Count != requirementCount))
                            scores.Add(new RequirementEx.Diff(requirementEx, scan));

                        scores.Sort((a, b) => a.Similarity.CompareTo(b.Similarity));
                    }
                }

                // Find the unmatched diff with the highest score and make the association.
                // Repeat until there are no more unmatched diffs.
                while (unmatchedDiffs.Count > 0)
                {
                    RequirementEx.Diff bestDiff = null;

                    foreach (var kvp in unmatchedDiffs)
                    {
                        var last = kvp.Value.LastOrDefault();
                        if (last == null)
                        {
                            bestDiff = new RequirementEx.Diff(kvp.Key, null);
                            break;
                        }

                        if (bestDiff == null || last.Similarity > bestDiff.Similarity)
                            bestDiff = last;
                    }

                    unmatchedDiffs.Remove(bestDiff.Left);

                    if (bestDiff.Right != null)
                    {
                        var minimumScore = 50.0f * Math.Min(bestDiff.Left.Requirements.Count(), bestDiff.Right.Requirements.Count());
                        var totalScore = bestDiff.Requirements.Sum(r => r.Similarity);
                        if (totalScore < minimumScore)
                        {
                            bestDiff = new RequirementEx.Diff(bestDiff.Left, null);
                        }
                        else
                        {
                            remaining.Remove(bestDiff.Right);

                            foreach (var kvp in unmatchedDiffs)
                                kvp.Value.RemoveAll(s => ReferenceEquals(s.Right, bestDiff.Right));
                        }
                    }

                    requirementDiffs.Add(bestDiff);
                }

                // leftRequirementExs has the left items
                var result = new List<Requirement.Diff>();

                foreach (var leftRequirementEx in leftRequirementExs)
                {
                    var diff = requirementDiffs.First(r => ReferenceEquals(r.Left, leftRequirementEx));
                    result.AddRange(diff.Requirements);
                }

                // If there's any items in right that no longer exist in left, try to place them next
                // to something that is still there.
                foreach (var rightRequirementEx in remaining)
                {
                    int insertAt = result.Count;
                    int index = rightRequirementExs.IndexOf(rightRequirementEx);
                    if (index > 0)
                    {
                        var before = rightRequirementExs[index - 1].Requirements.Last();
                        for (int i = 0; i < result.Count; i++)
                        {
                            if (ReferenceEquals(result[i].Right, before))
                            {
                                insertAt = i + 1;
                                break;
                            }
                        }

                        // If an item was added in the removed item slot, shift the removed item after the added item.
                        while (insertAt < result.Count && result[insertAt].Right == null)
                            ++insertAt;
                    }
                    else if (index < rightRequirementExs.Count - 1)
                    {
                        var after = rightRequirementExs[index + 1].Requirements.First();
                        for (int i = result.Count - 1; i >= 0; i--)
                        {
                            if (ReferenceEquals(result[i].Right, after))
                            {
                                insertAt = i;
                                break;
                            }
                        }
                    }

                    foreach (var requirement in rightRequirementEx.Requirements)
                        result.Insert(insertAt++, new Requirement.Diff(null, requirement, 0.0f));
                }

                // Merge neighboring groups
                for (int i = 1; i < result.Count; i++)
                {
                    if (result[i].Left != null)
                        continue;

                    var right = result[i].Right;
                    float bestDiffSimilarity = 0.0f;
                    int bestDiffIndex = -1;

                    for (int j = i - 1; j >= 0; j--)
                    {
                        if (result[j].Right != null)
                            break;

                        var diff = new Requirement.Diff(result[j].Left, right);
                        if (diff.Similarity > bestDiffSimilarity)
                        {
                            bestDiffSimilarity = diff.Similarity;
                            bestDiffIndex = j;
                        }
                    }

                    if (bestDiffSimilarity >= 50.0f)
                    {
                        result[bestDiffIndex] = new Requirement.Diff(result[bestDiffIndex].Left, right, bestDiffSimilarity);
                        bestDiffIndex++;

                        result.RemoveAt(i);

                        while (bestDiffIndex < i && right.IsCombining)
                        {
                            var diff = result[i];
                            result.RemoveAt(i);
                            result.Insert(bestDiffIndex++, diff);
                            right = diff.Right;
                        }

                        i--;
                    }
                }

                return result.ToArray();
            }
        }

        /// <summary>
        /// Creates a serialized string from the requirement group.
        /// </summary>
        /// <returns>Serialized requirement group string.</returns>
        public string Serialize(SerializationContext serializationContext)
        {
            var builder = new StringBuilder();
            Serialize(builder, serializationContext);
            return builder.ToString();
        }

        /// <summary>
        /// Creates a serialized string from the requirement group.
        /// </summary>
        /// <returns>Serialized requirement group string.</returns>
        public void Serialize(StringBuilder builder, SerializationContext serializationContext)
        {
            if (serializationContext.MinimumVersion == Version.Uninitialized)
                serializationContext = serializationContext.WithVersion(MinimumVersion());

            var enumerator = Requirements.GetEnumerator();
            if (enumerator.MoveNext())
            {
                do
                {
                    enumerator.Current.Serialize(builder, serializationContext);

                    if (!enumerator.MoveNext())
                        break;

                    builder.Append('_');
                } while (true);
            }
        }

        public SoftwareVersion MinimumVersion()
        {
            var minimumVersion = Version.MinimumVersion;
            foreach (var requirement in Requirements)
                minimumVersion = minimumVersion.OrNewer(requirement.MinimumVersion());

            return minimumVersion;
        }

        public uint MaximumAddress()
        {
            uint maximumAddress = 0;
            foreach (var requirement in Requirements)
            {
                if (requirement.Left.IsMemoryReference)
                    maximumAddress = Math.Max(maximumAddress, requirement.Left.Value);
                if (requirement.Right.IsMemoryReference)
                    maximumAddress = Math.Max(maximumAddress, requirement.Right.Value);
            }

            return maximumAddress;
        }

        public void UpdateRememberReferences()
        {
            if (Requirements.Any(r => r.Type == RequirementType.Remember))
            {
                uint rememberedIndex = 0;

                var requirementExs = RequirementEx.Combine(Requirements);
                UpdateRememberReferences(requirementExs, ref rememberedIndex, r => r.Type == RequirementType.PauseIf);
                UpdateRememberReferences(requirementExs, ref rememberedIndex, r => r.Type != RequirementType.PauseIf);
            }
        }

        private static void UpdateRememberReferences(IEnumerable<RequirementEx> requirementExs, ref uint rememberedIndex, Predicate<RequirementEx> check)
        {
            uint requirementIndex = 1;
            foreach (var requirementEx in requirementExs)
            {
                if (!check(requirementEx))
                {
                    requirementIndex += (uint)requirementEx.Requirements.Count;
                    continue;
                }

                foreach (var requirement in requirementEx.Requirements)
                {
                    if (requirement.Left.Type == FieldType.Recall)
                        requirement.Left = new Field { Type = FieldType.Recall, Size = FieldSize.DWord, Value = rememberedIndex };
                    if (requirement.Right.Type == FieldType.Recall)
                        requirement.Right = new Field { Type = FieldType.Recall, Size = FieldSize.DWord, Value = rememberedIndex };

                    if (requirement.Type == RequirementType.Remember)
                        rememberedIndex = requirementIndex;

                    ++requirementIndex;
                }
            }

        }
    }
}
