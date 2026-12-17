using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Contracts.Constants
{
    public static class GcpTopology
    {
        public const string DefaultProjectId = "local-enterprise-project";

        // Pub/Sub Topics
        public const string OrdersSubmittedTopic = "orders-submitted";
        public const string OrdersConfirmedTopic = "orders-confirmed";
        public const string OrdersDlqTopic = "orders-dlq";

        // Pub/Sub Subscriptions
        public const string OrdersSubmittedProcessorSub = "orders-submitted-processor-sub";
        public const string OrdersConfirmedInventorySub = "orders-confirmed-inventory-sub";
        public const string OrdersDlqAuditSub = "orders-dlq-audit-sub";

        // Spanner Configuration
        public const string SpannerInstanceId = "fulfillment-instance";
        public const string SpannerDatabaseId = "orders-spanner-db";

        public static string GetSpannerConnectionString(string projectId = DefaultProjectId) =>
            $"Data Source=projects/{projectId}/instances/{SpannerInstanceId}/databases/{SpannerDatabaseId}";

    }
}
