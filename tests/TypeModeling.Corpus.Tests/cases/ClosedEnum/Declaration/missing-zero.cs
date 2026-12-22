// 0 に当たる member の無い閉じた enum は既定値が名前の無い値になるので、TYPMOD018 が報告する
//@ expect TYPMOD018 #declaration
//# shared
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Level // #declaration
{
    Low = 1,
    High = 2,
}
