// 0 に当たる member の無い閉じた enum への TYPMOD018 の報告
// 理由: 既定値が名前の無い値になる宣言
//@ expect TYPMOD018 #declaration
//# shared
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Level // #declaration
{
    Low = 1,
    High = 2,
}
