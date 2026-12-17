using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Contracts.Events
{
    public record OrderRejectedEvent(
        string OrderId,
        string CorrelationId,
        string Reason,
        string RawPayload,
        DateTime RejectedAtUtc);
}
