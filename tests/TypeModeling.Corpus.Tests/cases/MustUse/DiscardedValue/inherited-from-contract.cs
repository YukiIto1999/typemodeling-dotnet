// interface の method と基底の method に付けた MustUse の実装と override の直接の呼び出しへの効き
// 実装の method に付けた MustUse のその直接の呼び出しへの効きと interface を経た呼び出しへの効かなさ
//@ expect TYPMOD017 #interface
//@ expect TYPMOD017 #implementation
//@ expect TYPMOD017 #generic-method
//@ expect TYPMOD017 #generic-type
//@ expect TYPMOD017 #override
//@ expect TYPMOD017 #own
//# shared
using TypeModeling.Domain;

public interface IGate
{
    [MustUse("開いたかを確かめないと閉じたまま進む")]
    bool Open();
}

public interface IFactory
{
    [MustUse]
    T Make<T>() where T : new();
}

public interface IRepository<T>
{
    [MustUse]
    T Find(int id);
}

public abstract class Store
{
    [MustUse]
    public abstract int Save();
}

public interface ILock
{
    bool Release();
}
//# form DiscardedValue
public sealed class Gate : IGate
{
    public bool Open() => true;
}

public sealed class Factory : IFactory
{
    public T Make<T>() where T : new() => new T();
}

public sealed class Repository<T> : IRepository<T> where T : new()
{
    public T Find(int id) => new T();
}

public sealed class FileStore : Store
{
    public override int Save() => 1;
}

public sealed class Lock : ILock
{
    [MustUse]
    public bool Release() => true;
}

public static class Use
{
    public static void Discard(IGate contract, Gate gate, Factory factory, Repository<int> repository, FileStore store, Lock held, ILock viaContract)
    {
        contract.Open(); // #interface
        gate.Open(); // #implementation
        factory.Make<int>(); // #generic-method
        repository.Find(1); // #generic-type
        store.Save(); // #override
        held.Release(); // #own
        viaContract.Release();
    }
}
