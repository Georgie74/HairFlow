using System.Data.Common;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Data;

public static class DatabaseErrors
{
    public static bool IsDataFailure(Exception error)
    {
        if (error is DatabaseUnavailableException or DbException or DbUpdateException) return true;
        if (error is AggregateException aggregate)
            return aggregate.InnerExceptions.Count > 0 && aggregate.InnerExceptions.All(IsDataFailure);
        return error.InnerException is not null && IsDataFailure(error.InnerException);
    }
}
