using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Transactions;

/// <summary>Saves the changes of a use case, their audit records and their events together, or not at all.</summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Runs the work in one transaction. A successful result is saved. A failed result or an
    /// exception saves nothing. Repositories that are called inside take part by themselves.
    /// <para>
    /// The work runs again when it collides with another transaction, so it must not change
    /// anything outside the database, and it must start from fresh reads.
    /// </para>
    /// <para>
    /// To save something and still refuse, such as a wrong code that counts as a try, return a
    /// success with that outcome as its value, and turn it into an error afterwards.
    /// After a duplicate key error MongoDB has already ended the transaction, so return at once.
    /// </para>
    /// </summary>
    Task<TResult> RunAsync<TResult>(
        Func<ITransaction, CancellationToken, Task<TResult>> work, CancellationToken cancellationToken)
        where TResult : Result;
}

public interface ITransaction
{
    /// <summary>Records a change. A transaction that writes something and audits nothing is refused.</summary>
    void Audit(AuditEntry entry);

    /// <summary>Adds an event for the worker. This is the only way to send a message to people.</summary>
    void Publish(OutboxEvent outboxEvent);

    /// <summary>
    /// Removes an event that was published earlier with the same type, ids and <see cref="OutboxEvent.NotBefore"/>.
    /// Only for an event that still waits for its time.
    /// </summary>
    void TakeBack(OutboxEvent outboxEvent);
}
