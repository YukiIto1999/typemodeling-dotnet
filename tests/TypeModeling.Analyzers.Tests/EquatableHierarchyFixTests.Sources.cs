namespace TypeModeling.Analyzers.Tests;

/// <summary>書き換える前と後の階層の source</summary>
public sealed partial class EquatableHierarchyFixTests
{
    private const string ClassLibrary = """
        using TypeModeling.Domain;

        namespace Library;

        /// <summary>図形</summary>
        [Closed]
        public abstract partial class Shape
        {
            private Shape() { }

            /// <summary>円</summary>
            [Equatable]
            public partial class Circle
            {
                /// <summary>半径</summary>
                public double Radius { get; }

                public Circle(double radius) => Radius = radius;
            }

            [Equatable]
            public partial class Square : System.IDisposable
            {
                public double Side { get; }

                public Square(double side) => Side = side;

                public void Dispose() { }
            }

            [Equatable]
            public partial class Empty
            {
            }

            public static bool Same(Shape left, Shape right) => left == right;
        }
        """;

    private const string RecordLibrary = """
        using TypeModeling.Domain;

        namespace Library;

        /// <summary>図形</summary>
        [Closed]
        public abstract record Shape
        {
            private Shape() { }

            /// <summary>円</summary>
            /// <param name="Radius">半径</param>
            public sealed record Circle(double Radius) : Shape;

            public sealed record Square(double Side) : Shape, System.IDisposable
            {
                public void Dispose() { }
            }

            public sealed record Empty : Shape;

            public static bool Same(Shape left, Shape right) => object.ReferenceEquals(left, right);
        }
        """;

    private const string ClassUse = """
        using Library;

        namespace Probe;

        internal static class Use
        {
            internal static Shape Create() => new Shape.Circle(radius: 2);

            internal static bool Moved(Shape shape, Shape.Circle circle) => shape != circle.WithRadius(1);

            internal static bool Missing(Shape? shape) => shape == null;

            internal static bool Same(Shape.Circle left, Shape.Circle right) => left == right;

            internal static bool Any<T>(T left, Shape right) where T : Shape => left == right && true;
        }
        """;

    private const string RecordUse = """
        using Library;

        namespace Probe;

        internal static class Use
        {
            internal static Shape Create() => new Shape.Circle(Radius: 2);

            internal static bool Moved(Shape shape, Shape.Circle circle) => !object.ReferenceEquals(shape, (circle with { Radius = 1 }));

            internal static bool Missing(Shape? shape) => shape == null;

            internal static bool Same(Shape.Circle left, Shape.Circle right) => left == right;

            internal static bool Any<T>(T left, Shape right) where T : Shape => object.ReferenceEquals(left, right) && true;
        }
        """;

    private const string OrderedClass = """
        using TypeModeling.Domain;

        namespace Probe;

        [Closed, Comparable]
        public abstract partial class Tree<T>
        {
            [Equatable]
            public partial class Leaf
            {
                public T Value { get; }

                public Leaf(T value)
                {
                    Value = value;
                }
            }

            [Closed]
            public abstract class Inner : Tree<T>
            {
            }
        }

        [Equatable]
        public sealed partial class Node<T> : Tree<T>.Inner
        {
            public Tree<T> Left { get; }

            public Tree<T> Right { get; }

            public Node(Tree<T> left, Tree<T> right)
            {
                Left = left;
                Right = right;
            }
        }
        """;

    private const string OrderedRecord = """
        using TypeModeling.Domain;

        namespace Probe;

        [Closed, Comparable]
        public abstract partial record Tree<T>
        {
            public sealed record Leaf(T Value) : Tree<T>;

            [Closed]
            public abstract record Inner : Tree<T>;
        }

        public sealed record Node<T>(Tree<T> Left, Tree<T> Right) : Tree<T>.Inner;
        """;
}
