namespace ParcelTracking.Domain.Common;

using System.Diagnostics;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034", Justification = "Nested types are intentional for discriminated union pattern.")]
public abstract class Result<T>
{
    private Result() { }

    public sealed class Success(T value) : Result<T>
    {
        public T Value { get; } = value;
    }

    public sealed class Failure(ServiceError error) : Result<T>
    {
        public ServiceError Error { get; } = error;
    }

    public static implicit operator Result<T>(T value) => new Success(value);
    public static implicit operator Result<T>(ServiceError error) => new Failure(error);

    public TResult Match<TResult>(Func<T, TResult> onSuccess, Func<ServiceError, TResult> onFailure)
        => this switch
        {
            Success s => onSuccess(s.Value),
            Failure f => onFailure(f.Error),
            _ => throw new UnreachableException()
        };
}
