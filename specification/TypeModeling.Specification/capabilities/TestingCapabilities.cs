namespace TypeModeling.Specification;

/// <summary>solution の閉包と repository のコメントを検査するアーキテクチャのテストの能力</summary>
public static partial class TestingCapabilities
{
    /// <summary>repository の project の棚卸し</summary>
    public static readonly Capability ProjectInventory = new("Testing.ProjectInventory")
    {
        Group = Group.Testing,
        Aspect = Aspect.Analysis,
        LibraryRationale =
            "analyzer は compilation の単位で動くので、solution の参照でたどれない project は検査から黙って漏れる。repository の全ての project を solution の閉包か、理由付きの除外に置かせる",
        Semantics =
            "repository の全ての C# の project は、solution の推移の参照の閉包に入るか、理由を持つ除外の表に載り、除外の表は存在しない project と閉包の中の project を持たない",
        Bands = Spans.Everywhere(new Provision.ByLibrary(InventoryForm)),
        Verifications = [Verification.TestingSupport],
    };

    /// <summary>閉じた class の assembly をまたぐ派生の検出</summary>
    public static readonly Capability ClosedHierarchyAcrossAssemblies = new(
        "Testing.ClosedHierarchyAcrossAssemblies"
    )
    {
        Group = Group.Testing,
        Aspect = Aspect.ExhaustivenessAndReachability,
        LibraryRationale =
            "7.3 から 14 の閉じた class は言語が閉じないので、別の assembly の派生は analyzer の無い compilation で書ける。build した閉包の全ての型を reflection で照合して、どの compilation から来た派生も見つける",
        Semantics = "閉じた class の直接の派生は、閉じた class と同じ assembly にだけある",
        Bands = Spans.Everywhere(new Provision.ByLibrary(ClosedHierarchyForm)),
        Verifications = [Verification.TestingSupport],
    };

    /// <summary>多態の JSON の派生の登録の網羅</summary>
    public static readonly Capability JsonDerivedTypeRegistration = new(
        "Testing.JsonDerivedTypeRegistration"
    )
    {
        Group = Group.Testing,
        Aspect = Aspect.ExhaustivenessAndReachability,
        LibraryRationale =
            "JsonPolymorphic の基底は登録の無い派生を直列化の実行の時に初めて拒む。派生が別の project にあると compilation の中では見えないので、閉包の全ての型で登録の漏れを探す",
        Semantics =
            "JsonPolymorphic を付けた型に代入できる閉包の全ての具象型は、その型の JsonDerivedType に登録されている",
        Bands = Spans.Everywhere(new Provision.ByLibrary(JsonRegistrationForm)),
        Verifications = [Verification.TestingSupport],
    };

    /// <summary>日本語のコメントの体言止めのラベルの規約の検査</summary>
    public static readonly Capability CommentLabels = new("Testing.CommentLabels")
    {
        Group = Group.Testing,
        Aspect = Aspect.Analysis,
        LibraryRationale =
            "analyzer は C# の compilation の中だけを読むので、TypeScript、SQL、設定の file のコメントは読めない。repository の全ての file のコメントを一つの判定で読み、言語ごとに判定を分けない",
        Semantics =
            "理由を持つ除外の表の外の全ての file で、日本語を含むコメントの行は、句読点とその代わりの空白を使わず、「および」と「または」で関心を束ねず、用言で終わらない。除外の表は、どの file も覆わない除外を持たない",
        Bands = Spans.Everywhere(new Provision.ByLibrary(CommentLabelForm)),
        Verifications = [Verification.TestingSupport],
    };

    private static Form InventoryForm =>
        new(
            "InventoryViolations",
            "SolutionClosureConformance.InventoryViolations(await SolutionClosureLoader.LoadAsync(…), await SolutionClosureConformance.RepoProjectPathsAsync(root, cancellationToken), excluded) が空であることを assert する",
            LanguageVersion.CSharp73
        );

    private static Form ClosedHierarchyForm =>
        new(
            "ClosedHierarchyViolations",
            "SolutionClosureConformance.ClosedHierarchyViolations(closure) が空であることを assert する。generic の閉じた class は型の定義で照合する",
            LanguageVersion.CSharp73
        );

    private static Form JsonRegistrationForm =>
        new(
            "JsonRegistrationViolations",
            "SolutionClosureConformance.ClosedHierarchyViolations(closure) が、登録の無い派生を base X <- unregistered subtype Y として返す",
            LanguageVersion.CSharp73
        );

    private static Form CommentLabelForm =>
        new(
            "CommentLabelViolations",
            "await CommentLabelConformance.ViolationsAsync(root, excluded, cancellationToken) が空であることを assert する。違反は src/Order.cs:12: 値を返す。 (punctuation, predicate ending) の形で返る",
            LanguageVersion.CSharp73
        );
}
