using SqlTrainer.Core.Models;

namespace SqlTrainer.Core.Abstractions;

/// <summary>Decides whether a learner's result matches the sample solution's result.</summary>
public interface IResultComparer
{
    /// <param name="expected">Result of the sample solution.</param>
    /// <param name="actual">Result of the learner's query.</param>
    /// <param name="orderMatters">
    /// True if the row order counts. It does when the sample solution sorts its result
    /// (see <see cref="SqlText.ContainsOrderBy"/>); otherwise rows are compared as a multiset.
    /// </param>
    CheckResult Compare(ResultSet expected, ResultSet actual, bool orderMatters);
}
