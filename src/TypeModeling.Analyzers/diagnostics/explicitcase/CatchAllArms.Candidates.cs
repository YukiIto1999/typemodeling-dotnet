using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.ExplicitCase;

/// <summary>位置に当てた pattern の報告を判定する候補</summary>
/// <remarks>明示した位置の候補と下位の位置を暗黙に受理する候補</remarks>
internal sealed partial class CatchAllArms
{
    /// <summary>明示した位置の将来の case の受理を判定する候補</summary>
    /// <param name="Node">pattern が当たる位置の節</param>
    /// <param name="Position">pattern が当たる位置</param>
    /// <param name="Pattern">位置に当てた pattern の最上位</param>
    /// <param name="Opaque">not か list pattern の内側の位置なら true</param>
    /// <param name="Conversions">型の重なりを判定する変換</param>
    private readonly record struct Candidate(
        PositionNode Node,
        CasePosition Position,
        IPatternOperation Pattern,
        bool Opaque,
        TypeConversions Conversions
    )
    {
        /// <summary>pattern が後から足す case を受け取る場合の報告</summary>
        /// <returns>保護対象の将来の case を受理する pattern の報告か null</returns>
        /// <remarks>別経路で共有する値の保護を含む不透明な pattern の保守的な判定</remarks>
        internal CatchAll? Report()
        {
            var pattern = Pattern;
            var families = Position.Families(
                Node.Overlapping(Conversions).Select(peer => peer.Position).OfType<CasePosition>()
            );
            var family = Opaque
                ? families.FirstOrDefault()
                : families.FirstOrDefault(candidate =>
                    candidate.Accepts(pattern) != Acceptance.Never
                );
            return family is null ? null : new CatchAll(pattern.Syntax, family.Name);
        }
    }

    /// <summary>下位の位置を暗黙に受理する pattern の判定候補</summary>
    /// <param name="Node">pattern が当たる位置の節</param>
    /// <param name="Pattern">位置に当てた pattern の最上位</param>
    /// <param name="Conversions">型の重なりを判定する変換</param>
    private readonly record struct Covering(
        PositionNode Node,
        IPatternOperation Pattern,
        TypeConversions Conversions
    )
    {
        /// <summary>暗黙に受理される保護対象の位置の報告</summary>
        /// <returns>この pattern の構文に対応付けた保護対象の型ごとの報告</returns>
        /// <remarks>同じ値を取り出す別経路の下位位置を含む判定</remarks>
        internal IEnumerable<CatchAll> Report()
        {
            var pattern = Pattern;
            var conversions = Conversions;
            return Node.Overlapping(conversions)
                .Prepend(Node)
                .SelectMany(owner => owner.Children)
                .Where(part =>
                    PatternSilence.Toward(pattern, part, conversions) != Acceptance.Never
                )
                .SelectMany(part => part.ProtectedNames())
                .Distinct()
                .Select(name => new CatchAll(pattern.Syntax, name));
        }
    }
}
