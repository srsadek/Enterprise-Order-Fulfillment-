using Google.Api.Gax;
using Google.Cloud.PubSub.V1;
using Grpc.Core;
using Shared.Contracts.Constants;
using System;
using System.Collections.Generic;
using System.Text;

namespace EmulatorProvisioner.Services
{
    public sealed class PubSubProvisioner (string projectId)
    {
        public async Task ProvisionAsync()
        {
            var publisherClient = await new PublisherServiceApiClientBuilder
            {
                EmulatorDetection = EmulatorDetection.EmulatorOnly
            }.BuildAsync();

            var subscriberClient = await new SubscriberServiceApiClientBuilder
            {
                EmulatorDetection = EmulatorDetection.EmulatorOnly
            }.BuildAsync();

            var topology = new (string Topic, string Subscription)[]
            {
            (GcpTopology.OrdersSubmittedTopic, GcpTopology.OrdersSubmittedProcessorSub),
            (GcpTopology.OrdersConfirmedTopic, GcpTopology.OrdersConfirmedInventorySub),
            (GcpTopology.OrdersDlqTopic, GcpTopology.OrdersDlqAuditSub)
            };

            foreach (var (topicId, subId) in topology)
            {
                var topicName = TopicName.FromProjectTopic(projectId, topicId);
                await CreateTopicIdempotentAsync(publisherClient, topicName, topicId);

                var subName = SubscriptionName.FromProjectSubscription(projectId, subId);
                await CreateSubscriptionIdempotentAsync(subscriberClient, subName, topicName, subId);
            }
        }

        private static async Task CreateTopicIdempotentAsync(
        PublisherServiceApiClient client, TopicName topicName, string topicId)
        {
            try
            {
                await client.CreateTopicAsync(topicName);
                Console.WriteLine($"[Pub/Sub] Created topic: {topicId}");
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.AlreadyExists)
            {
                Console.WriteLine($"[Pub/Sub] Topic already exists: {topicId}");
            }
        }

        private static async Task CreateSubscriptionIdempotentAsync(
            SubscriberServiceApiClient client, SubscriptionName subName, TopicName topicName, string subId)
        {
            try
            {
                await client.CreateSubscriptionAsync(subName, topicName, pushConfig: null, ackDeadlineSeconds: 30);
                Console.WriteLine($"[Pub/Sub] Created subscription: {subId}");
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.AlreadyExists)
            {
                Console.WriteLine($"[Pub/Sub] Subscription already exists: {subId}");
            }
        }
    }
}
