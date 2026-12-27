using Jamiras.DataModels;
using Jamiras.ViewModels;
using RATools.Data;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace RATools.ViewModels
{
    [DebuggerDisplay("{Label}")]
    public class RequirementGroupViewModel : ViewModelBase
    {
        public RequirementGroupViewModel(string label,
            IEnumerable<Requirement> requirements,
            NumberFormat numberFormat,
            IDictionary<uint, CodeNote> notes)
        {
            Label = label;

            var list = new List<RequirementViewModel>();
            CodeNote parentNote = null;
            foreach (var requirement in requirements)
            {
                list.Add(new RequirementViewModel(requirement, numberFormat, notes, parentNote));
                parentNote = UpdateParentNote(requirement, parentNote, notes);
            }

            UpdateDependencies(list);
            Requirements = list;
        }

        public RequirementGroupViewModel(string label)
        {
            Label = label;
            Requirements = new List<RequirementViewModel>();
        }

        private const int MinimumMatchingScore = 12;

        private static void UpdateDependencies(List<RequirementViewModel> list)
        {
            bool isValueDependentOnPreviousRequirement = false;
            foreach (var requirement in list)
            {
                requirement.IsValueDependentOnPreviousRequirement = isValueDependentOnPreviousRequirement;

                if (requirement.Requirement == null)
                    continue;

                switch (requirement.Requirement.Type)
                {
                    case RequirementType.AddAddress:
                    case RequirementType.AddSource:
                    case RequirementType.SubSource:
                        isValueDependentOnPreviousRequirement = true;
                        break;

                    default:
                        isValueDependentOnPreviousRequirement = false;
                        break;
                }
            }
        }

        private static CodeNote UpdateParentNote(Requirement requirement, CodeNote parentNote, IDictionary<uint, CodeNote> notes)
        {
            if (requirement.Type != RequirementType.AddAddress)
                return null;

            if (!requirement.Left.IsMemoryReference)
                return parentNote;

            var leftNote = CodeNote.ResolveNote(requirement.Left.Value, notes, parentNote);
            return (leftNote != null && leftNote.IsPointer) ? leftNote : null;
        }

        public RequirementGroupViewModel(string label, IEnumerable<Requirement.Diff> diffs, NumberFormat numberFormat, IDictionary<uint, CodeNote> notes)
        {
            Label = label;

            var list = new List<RequirementViewModel>();

            foreach (var diff in diffs)
            {
                var comparisonViewModel = new RequirementComparisonViewModel(diff.Left, diff.Right, numberFormat, notes, null);
                list.Add(comparisonViewModel);
            }

            UpdateDependencies(list);

            Requirements = list;
        }

        public RequirementGroupViewModel(string label, IEnumerable<string> requirements, IEnumerable<string> compareRequirements, NumberFormat numberFormat, IDictionary<uint, CodeNote> notes)
        {
            Label = label;

            var unmatchedCompareRequirements = new List<string>(compareRequirements);
            var matches = new Dictionary<string, string>();
            var unmatchedRequirements = new List<string>();

            // first pass: find exact matches
            foreach (var requirement in requirements)
            {
                bool matched = false;
                for (int i = 0; i < unmatchedCompareRequirements.Count; i++)
                {
                    if (unmatchedCompareRequirements[i] == requirement)
                    {
                        matches[requirement] = unmatchedCompareRequirements[i];
                        unmatchedCompareRequirements.RemoveAt(i);
                        matched = true;
                        break;
                    }
                }

                if (!matched)
                    unmatchedRequirements.Add(requirement);
            }

            // second pass: find close matches
            while (unmatchedRequirements.Count > 0)
            {
                var bestScore = MinimumMatchingScore / 2 - 1;
                var matchIndex = -1;
                var compareIndex = -1;

                for (var i = 0; i < unmatchedRequirements.Count; i++)
                {
                    var requirement = unmatchedRequirements[i];
                    if (requirement[0] != '?')
                    {
                        var parts = requirement.Split('=');
                        if (parts.Length == 2)
                        {
                            for (var j = 0; j < unmatchedCompareRequirements.Count; j++)
                            {
                                var parts2 = unmatchedCompareRequirements[j].Split('=');
                                if (parts2.Length == 2)
                                {
                                    var score = (parts2[1] == parts[1]) ? parts[1].Length + 4 : 0;
                                    if (parts2[0] == parts[0])
                                    {
                                        score += 8;
                                    }
                                    else
                                    {
                                        int int1, int2;

                                        if (parts[0].StartsWith("0x") && !parts2[0].StartsWith("0x"))
                                        {
                                            if (Int32.TryParse(parts[0].Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int1) &&
                                                Int32.TryParse(parts2[0], out int2) && int1 == int2)
                                            {
                                                score += 8;
                                            }
                                        }
                                        else if (!parts[0].StartsWith("0x") && parts2[0].StartsWith("0x"))
                                        {
                                            if (Int32.TryParse(parts2[0].Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int1) &&
                                                Int32.TryParse(parts[0], out int2) && int1 == int2)
                                            {
                                                score += 8;
                                            }
                                        }

                                    }
                                    
                                    if (score > bestScore)
                                    {
                                        bestScore = score;
                                        matchIndex = i;
                                        compareIndex = j;
                                    }
                                }
                            }
                        }
                    }
                }

                if (matchIndex == -1)
                    break;

                matches[unmatchedRequirements[matchIndex]] = unmatchedCompareRequirements[compareIndex];
                unmatchedRequirements.RemoveAt(matchIndex);
                unmatchedCompareRequirements.RemoveAt(compareIndex);
            }

            var pairs = new List<Tuple<string, string>>(matches.Count + unmatchedCompareRequirements.Count);
            foreach (var requirement in requirements)
            {
                string match;
                matches.TryGetValue(requirement, out match);
                pairs.Add(new Tuple<string, string>(requirement, match));
            }

            // insert any unmatched comparison requirements
            if (unmatchedCompareRequirements.Count > 0)
            {
                var compareRequirementsList = new List<string>(compareRequirements);

                foreach (var requirement in unmatchedCompareRequirements)
                {
                    var requirementIndex = compareRequirementsList.IndexOf(requirement);
                    var prevRequirement = (requirementIndex > 0) ? compareRequirementsList[requirementIndex - 1] : null;
                    var nextRequirement = (requirementIndex < compareRequirementsList.Count - 1) ? compareRequirementsList[requirementIndex + 1] : null;

                    bool inserted = false;
                    for (int i = 0; i < pairs.Count; i++)
                    {
                        if (prevRequirement != null && pairs[i].Item2 == prevRequirement)
                        {
                            pairs.Insert(i + 1, new Tuple<string, string>(null, requirement));
                            inserted = true;
                            break;
                        }

                        if (nextRequirement != null && pairs[i].Item2 == nextRequirement)
                        {
                            pairs.Insert(i, new Tuple<string, string>(null, requirement));
                            inserted = true;
                            break;
                        }
                    }

                    if (!inserted)
                        pairs.Add(new Tuple<string, string>(null, requirement));
                }
            }

            var list = new List<RequirementViewModel>();
            foreach (var pair in pairs)
                list.Add(new RequirementComparisonViewModel(pair.Item1, pair.Item2));

            Requirements = list;
        }

        public string Label { get; private set; }
        public IEnumerable<RequirementViewModel> Requirements { get; private set; }

        internal void OnShowHexValuesChanged(ModelPropertyChangedEventArgs e)
        {
            foreach (var requirement in Requirements)
                requirement.OnShowHexValuesChanged(e);
        }

        public bool RequirementsAreEqual(RequirementGroupViewModel that)
        {
            // quick check to make sure the same number of requirements exist
            if (Requirements.Count() != that.Requirements.Count())
                return false;

            // convert to requirement clauses and compare
            var requirementExs = RequirementEx.Combine(Requirements.Select(r => r.Requirement));
            var compareRequirementExs = RequirementEx.Combine(that.Requirements.Select(r => r.Requirement));

            if (requirementExs.Count != compareRequirementExs.Count)
                return false;

            foreach (var requirementEx in requirementExs)
            {
                bool matched = false;
                for (int i = 0; i < compareRequirementExs.Count; i++)
                {
                    if (compareRequirementExs[i] == requirementEx)
                    {
                        compareRequirementExs.RemoveAt(i);
                        matched = true;
                        break;
                    }
                }

                if (!matched)
                    return false;
            }

            return true;
        }
    }
}
