using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.EkipApplication;
using Ekip.Api.Grpc.Messaging;
using Ekip.Api.Grpc.User;
using Ekip.Api.Grpc.UserRelation;
using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Errors.Messaging;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Xunit;

namespace Ekip.IntegrationTests.Features.Messaging;

[Collection("IntegrationTests")]
public sealed class MessagingTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task StartDirectConversation_ConcurrentMutualRequests_ShouldCreateStrictlyOneCanonicalConversation()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var messagingClient = new MessagingGrpc.MessagingGrpcClient(channel);

        var userA = await RegisterTestUserAsync(userClient, "direct_a");
        var userB = await RegisterTestUserAsync(userClient, "direct_b");

        // Fire 8 concurrent requests in both directions (A -> B and B -> A)
        var tasks = Enumerable.Range(0, 8).Select(async i =>
        {
            var req = i % 2 == 0
                ? new StartDirectConversationGrpcRequest { RequesterId = userA.ToString("D"), TargetUserId = userB.ToString("D") }
                : new StartDirectConversationGrpcRequest { RequesterId = userB.ToString("D"), TargetUserId = userA.ToString("D") };

            try
            {
                var res = await messagingClient.StartDirectConversationAsync(req);
                return (Guid?)Guid.Parse(res.ConversationId);
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
            {
                AssertRpcError(ex, StatusCode.FailedPrecondition, EkipErrors.CreationInProgress.Code);
                return null;
            }
        });

        var results = await Task.WhenAll(tasks);
        var createdIds = results.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var conversationId = Assert.Single(createdIds);

        // Subsequent calls from either direction must return the exact same ConversationId
        var checkAB = await messagingClient.StartDirectConversationAsync(new StartDirectConversationGrpcRequest
        {
            RequesterId = userA.ToString("D"),
            TargetUserId = userB.ToString("D")
        });
        var checkBA = await messagingClient.StartDirectConversationAsync(new StartDirectConversationGrpcRequest
        {
            RequesterId = userB.ToString("D"),
            TargetUserId = userA.ToString("D")
        });

        Assert.Equal(conversationId, Guid.Parse(checkAB.ConversationId));
        Assert.Equal(conversationId, Guid.Parse(checkBA.ConversationId));

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var conversations = await db.Set<Conversation>()
            .Where(c => c.Id == conversationId)
            .ToListAsync();

        var conv = Assert.Single(conversations);
        Assert.True(conv.ParticipantOneId!.Value.CompareTo(conv.ParticipantTwoId!.Value) < 0);

        var participants = await db.Set<ConversationParticipant>()
            .Where(p => p.ConversationId == conversationId)
            .ToListAsync();

        Assert.Equal(2, participants.Count);
        Assert.All(participants, p => Assert.True(p.IsActive));
    }

    [Fact]
    public async Task DirectConversation_BlockEnforcement_BeforeAndMidConversation_ShouldBlockSendAndEdit()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var relationClient = new UserRelationGrpc.UserRelationGrpcClient(channel);
        var messagingClient = new MessagingGrpc.MessagingGrpcClient(channel);

        var alice = await RegisterTestUserAsync(userClient, "alice_blk");
        var (bob, bobToken) = await RegisterAndLoginTestUserAsync(userClient, "bob_blk");

        var startRes = await messagingClient.StartDirectConversationAsync(new StartDirectConversationGrpcRequest
        {
            RequesterId = alice.ToString("D"),
            TargetUserId = bob.ToString("D")
        });
        var conversationId = startRes.ConversationId;

        var firstMsgRes = await messagingClient.SendMessageAsync(new SendMessageGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            SenderId = alice.ToString("D"),
            ConversationId = conversationId,
            Type = (int)ChatMessageType.Text,
            ContentText = "Hello Bob before block!"
        });

        // Bob blocks Alice mid-conversation
        await relationClient.BlockUserAsync(new BlockUserGrpcRequest
        {
            TargetUserId = alice.ToString("D")
        }, headers: AuthHeaders(bobToken));

        // 1. Alice cannot send new messages
        var aliceSendEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.SendMessageAsync(new SendMessageGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                SenderId = alice.ToString("D"),
                ConversationId = conversationId,
                Type = (int)ChatMessageType.Text,
                ContentText = "Are you there?"
            }).ResponseAsync);
        AssertRpcError(aliceSendEx, StatusCode.PermissionDenied, MessagingErrors.DirectChatBlocked.Code);

        // 2. Bob also cannot send messages while block is active
        var bobSendEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.SendMessageAsync(new SendMessageGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                SenderId = bob.ToString("D"),
                ConversationId = conversationId,
                Type = (int)ChatMessageType.Text,
                ContentText = "Testing while blocked"
            }).ResponseAsync);
        AssertRpcError(bobSendEx, StatusCode.PermissionDenied, MessagingErrors.DirectChatBlocked.Code);

        // 3. Alice cannot edit her previous message in a blocked chat
        var editEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.EditChatMessageAsync(new EditChatMessageGrpcRequest
            {
                EditorUserId = alice.ToString("D"),
                MessageId = firstMsgRes.MessageId,
                NewContentText = "Trying to edit while blocked"
            }).ResponseAsync);
        AssertRpcError(editEx, StatusCode.PermissionDenied, MessagingErrors.DirectChatBlocked.Code);

        // 4. Starting direct conversation while blocked fails
        var startEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.StartDirectConversationAsync(new StartDirectConversationGrpcRequest
            {
                RequesterId = alice.ToString("D"),
                TargetUserId = bob.ToString("D")
            }).ResponseAsync);
        AssertRpcError(startEx, StatusCode.PermissionDenied, MessagingErrors.DirectChatBlocked.Code);

        // Bob unblocks Alice => messaging resumes cleanly
        await relationClient.UnblockUserAsync(new UnblockUserGrpcRequest
        {
            TargetUserId = alice.ToString("D")
        }, headers: AuthHeaders(bobToken));

        var resumedMsg = await messagingClient.SendMessageAsync(new SendMessageGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            SenderId = alice.ToString("D"),
            ConversationId = conversationId,
            Type = (int)ChatMessageType.Text,
            ContentText = "Unblocked now!"
        });
        Assert.NotEqual(Guid.Empty, Guid.Parse(resumedMsg.MessageId));
    }

    [Fact]
    public async Task SendMessage_Idempotency_RedisHit_DatabaseFallbackAfterEviction_And_ScopedPerSender_ShouldBeBulletproof()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var messagingClient = new MessagingGrpc.MessagingGrpcClient(channel);

        var sender = await RegisterTestUserAsync(userClient, "idem_sender");
        var receiver = await RegisterTestUserAsync(userClient, "idem_receiver");

        var convRes = await messagingClient.StartDirectConversationAsync(new StartDirectConversationGrpcRequest
        {
            RequesterId = sender.ToString("D"),
            TargetUserId = receiver.ToString("D")
        });
        var conversationId = Guid.Parse(convRes.ConversationId);
        var idempotencyKey = Guid.CreateVersion7();

        var request = new SendMessageGrpcRequest
        {
            IdempotencyKey = idempotencyKey.ToString("D"),
            SenderId = sender.ToString("D"),
            ConversationId = conversationId.ToString("D"),
            Type = (int)ChatMessageType.Text,
            ContentText = "Exactly once delivery!"
        };

        // 1st send
        var res1 = await messagingClient.SendMessageAsync(request);
        // 2nd send (hits Redis cache)
        var res2 = await messagingClient.SendMessageAsync(request);
        Assert.Equal(res1.MessageId, res2.MessageId);

        // Evict Redis idempotency key to simulate TTL expiration / Redis failover
        using (var redisScope = Factory.Services.CreateScope())
        {
            var multiplexer = redisScope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>();
            var redisDb = multiplexer.GetDatabase();
            await redisDb.KeyDeleteAsync(RedisSchemaKey.SendMessageIdempotency(sender, idempotencyKey));
        }

        // 3rd send (Redis misses => hits PostgreSQL (sender_id, idempotency_key) fallback without 23505 error!)
        var res3 = await messagingClient.SendMessageAsync(request);
        Assert.Equal(res1.MessageId, res3.MessageId);

        // Receiver using the SAME idempotencyKey GUID succeeds (scoped per sender_id)
        var receiverMsg = await messagingClient.SendMessageAsync(new SendMessageGrpcRequest
        {
            IdempotencyKey = idempotencyKey.ToString("D"),
            SenderId = receiver.ToString("D"),
            ConversationId = conversationId.ToString("D"),
            Type = (int)ChatMessageType.Text,
            ContentText = "Same key from different user works!"
        });
        Assert.NotEqual(res1.MessageId, receiverMsg.MessageId);

        using var dbScope = Factory.Services.CreateScope();
        var db = dbScope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var senderMessagesCount = await db.Set<ChatMessage>()
            .CountAsync(m => m.ConversationId == conversationId && m.SenderId == sender);
        Assert.Equal(1, senderMessagesCount);

        var receiverParticipant = await db.Set<ConversationParticipant>()
            .SingleAsync(p => p.ConversationId == conversationId && p.UserId == receiver);
        Assert.Equal(1, receiverParticipant.UnreadCount);
    }

    [Fact]
    public async Task EkipGroupChat_EventDrivenLifecycle_ConcurrentSendAndMarkAsReadStorm_And_KickRevocation_ShouldWorkEndToEnd()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var appClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);
        var messagingClient = new MessagingGrpc.MessagingGrpcClient(channel);

        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();
        var (hostId, hostToken) = await RegisterAndLoginTestUserAsync(userClient, "grp_host");
        var (member1, member1Token) = await RegisterAndLoginTestUserAsync(userClient, "grp_m1");
        var (member2, member2Token) = await RegisterAndLoginTestUserAsync(userClient, "grp_m2");
        var (member3, member3Token) = await RegisterAndLoginTestUserAsync(userClient, "grp_m3");
        var stranger = await RegisterTestUserAsync(userClient, "grp_stranger");

        var createEkipReq = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = "Tehran Hiking Crew",
            Description = "Friday morning trail hike with group chat coordination.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Hiking",
            CityId = cityId.ToString("D"),
            LocationName = "Darband Trailhead",
            AddressDetail = "Darband Square, Main Entrance",
            Latitude = 35.8180,
            Longitude = 51.4260,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 6,
            EventDateTimeUtc = nowUtc.AddDays(5).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(3).ToString("O"),
            DurationHours = 4.0,
            TargetGender = (int)EkipTargetGender.Any,
            PremiumOnly = false,
            IsAutoAccept = true
        };
        createEkipReq.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var ekipRes = await ekipClient.CreateEkipAsync(createEkipReq, headers: AuthHeaders(hostToken));
        var ekipId = Guid.Parse(ekipRes.EkipId);

        // 1. Wait for EkipPublishedSyncConversationConsumer to create the Group Conversation
        Guid groupConversationId = Guid.Empty;
        var groupCreated = await WaitUntilAsync(async () =>
        {
            using var s = Factory.Services.CreateScope();
            var db = s.ServiceProvider.GetRequiredService<EkipDbContext>();
            var conv = await db.Set<Conversation>().FirstOrDefaultAsync(c => c.EkipId == ekipId);
            if (conv is null) return false;
            groupConversationId = conv.Id;
            return true;
        }, TimeSpan.FromSeconds(10));

        Assert.True(groupCreated, "Group conversation was not created by EkipPublishedSyncConversationConsumer.");

        // 2. Three members apply with IsAutoAccept = true
        foreach (var mToken in new[] { member1Token, member2Token, member3Token })
        {
            await appClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                JoinType = (int)EkipComposition.Solo,
                IntroNote = "Excited to join the hike!"
            }, headers: AuthHeaders(mToken));
        }

        // Wait for ApplicationApprovedSyncConversationConsumer to add all 3 members (total 4 active participants)
        var allMembersSynced = await WaitUntilAsync(async () =>
        {
            using var s = Factory.Services.CreateScope();
            var db = s.ServiceProvider.GetRequiredService<EkipDbContext>();
            var activeCount = await db.Set<ConversationParticipant>()
                .CountAsync(p => p.ConversationId == groupConversationId && p.IsActive);
            return activeCount == 4;
        }, TimeSpan.FromSeconds(10));

        Assert.True(allMembersSynced, "Approved members were not synced to the group conversation.");

        // 3. Stranger cannot read or send messages in the Ekip Group Chat
        var strangerReadEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.GetConversationMessagesAsync(new GetConversationMessagesGrpcRequest
            {
                ConversationId = groupConversationId.ToString("D"),
                ViewerUserId = stranger.ToString("D")
            }).ResponseAsync);
        AssertRpcError(strangerReadEx, StatusCode.FailedPrecondition, MessagingErrors.ParticipantNotActive.Code);

        // 4. High-Concurrency Send Storm: Host, member1, and member2 send 2 messages each (6 messages total) concurrently
        var senders = new[] { hostId, member1, member2, hostId, member1, member2 };
        var sendTasks = senders.Select((sId, idx) =>
            messagingClient.SendMessageAsync(new SendMessageGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                SenderId = sId.ToString("D"),
                ConversationId = groupConversationId.ToString("D"),
                Type = (int)ChatMessageType.Text,
                ContentText = $"Concurrent group message #{idx + 1}"
            }).ResponseAsync);

        var sendResponses = await Task.WhenAll(sendTasks);
        Assert.Equal(6, sendResponses.Length);

        // member3 did not send any of the 6 user messages => UnreadCount must be exactly 6 (SystemEvents did NOT inflate UnreadCount!)
        var member3Convs = await messagingClient.GetConversationsAsync(new GetConversationsGrpcRequest
        {
            UserId = member3.ToString("D")
        });
        var member3GroupItem = Assert.Single(member3Convs.Items, c => c.Id == groupConversationId.ToString("D"));
        Assert.Equal(6, member3GroupItem.UnreadCount);

        // 5. Monotonic MarkAsRead: member3 marks latest message read => UnreadCount = 0; then sends older message ID => still 0
        var messagesPage = await messagingClient.GetConversationMessagesAsync(new GetConversationMessagesGrpcRequest
        {
            ConversationId = groupConversationId.ToString("D"),
            ViewerUserId = member3.ToString("D"),
            PageSize = 20
        });
        var newestMsgId = messagesPage.Items.First().Id;
        var oldestMsgId = messagesPage.Items.Last().Id;

        await messagingClient.MarkAsReadAsync(new MarkAsReadGrpcRequest
        {
            UserId = member3.ToString("D"),
            ConversationId = groupConversationId.ToString("D"),
            LastReadMessageId = newestMsgId
        });

        // Out-of-order older message ID should not regress read pointer or inflate UnreadCount
        await messagingClient.MarkAsReadAsync(new MarkAsReadGrpcRequest
        {
            UserId = member3.ToString("D"),
            ConversationId = groupConversationId.ToString("D"),
            LastReadMessageId = oldestMsgId
        });

        var member3ConvsAfterRead = await messagingClient.GetConversationsAsync(new GetConversationsGrpcRequest
        {
            UserId = member3.ToString("D")
        });
        Assert.Equal(0, Assert.Single(member3ConvsAfterRead.Items).UnreadCount);

        // 6. Kick member3 from the Ekip => MemberKickedSyncConversationConsumer revokes chat access
        using (var kickScope = Factory.Services.CreateScope())
        {
            var db = kickScope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = kickScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var ekipMember3 = await db.Set<EkipMember>()
                .SingleAsync(m => m.EkipId == ekipId && m.UserId == member3);

            var kickRes = ekipMember3.Kick(hostId, "Violated group rules", DateTime.UtcNow);
            Assert.True(kickRes.IsSuccess);
            await uow.SaveChangesAsync();
        }

        var kickSynced = await WaitUntilAsync(async () =>
        {
            using var s = Factory.Services.CreateScope();
            var db = s.ServiceProvider.GetRequiredService<EkipDbContext>();
            var p = await db.Set<ConversationParticipant>()
                .SingleAsync(x => x.ConversationId == groupConversationId && x.UserId == member3);
            return !p.IsActive;
        }, TimeSpan.FromSeconds(10));

        Assert.True(kickSynced, "Kicked member was not deactivated in the group conversation.");

        // Kicked member3 is immediately blocked from reading or sending messages in the group chat
        var kickedSendEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.SendMessageAsync(new SendMessageGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                SenderId = member3.ToString("D"),
                ConversationId = groupConversationId.ToString("D"),
                Type = (int)ChatMessageType.Text,
                ContentText = "Should fail after kick"
            }).ResponseAsync);
        AssertRpcError(kickedSendEx, StatusCode.FailedPrecondition, MessagingErrors.ParticipantNotActive.Code);

        var kickedReadEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.GetConversationMessagesAsync(new GetConversationMessagesGrpcRequest
            {
                ConversationId = groupConversationId.ToString("D"),
                ViewerUserId = member3.ToString("D")
            }).ResponseAsync);
        AssertRpcError(kickedReadEx, StatusCode.FailedPrecondition, MessagingErrors.ParticipantNotActive.Code);
    }

    [Fact]
    public async Task EditAndDelete_PreservesLastMessageTimestamp_SupportsHostModeration_PostGisJsonb_And_KeysetPagination()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var messagingClient = new MessagingGrpc.MessagingGrpcClient(channel);

        var user1 = await RegisterTestUserAsync(userClient, " rich_u1");
        var user2 = await RegisterTestUserAsync(userClient, "rich_u2");
        var user3 = await RegisterTestUserAsync(userClient, "rich_u3");

        // Conversation 1 (with messages)
        var conv1Res = await messagingClient.StartDirectConversationAsync(new StartDirectConversationGrpcRequest
        {
            RequesterId = user1.ToString("D"),
            TargetUserId = user2.ToString("D")
        });
        var conv1Id = conv1Res.ConversationId;

        // Conversation 2 (empty conversation with 0 messages to test COALESCE(last_message_at_utc, created_at_utc) pagination!)
        var conv2Res = await messagingClient.StartDirectConversationAsync(new StartDirectConversationGrpcRequest
        {
            RequesterId = user1.ToString("D"),
            TargetUserId = user3.ToString("D")
        });
        var conv2Id = conv2Res.ConversationId;

        // Send Image Attachment message + Location message + Text Reply in Conversation 1
        var assetId = Guid.CreateVersion7();
        var imgMsg = await messagingClient.SendMessageAsync(new SendMessageGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            SenderId = user1.ToString("D"),
            ConversationId = conv1Id,
            Type = (int)ChatMessageType.Image,
            ContentText = "Photo from cafe",
            Attachment = new ChatAttachmentGrpcInput
            {
                AssetId = assetId.ToString("D"),
                FileName = "cafe.jpg",
                MimeType = "image/jpeg",
                FileSizeBytes = 204_800,
                Width = 1920,
                Height = 1080
            }
        });

        var locMsg = await messagingClient.SendMessageAsync(new SendMessageGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            SenderId = user2.ToString("D"),
            ConversationId = conv1Id,
            Type = (int)ChatMessageType.Location,
            Location = new GeoLocationGrpcInput { Latitude = 35.6892, Longitude = 51.3890 },
            ReplyToMessageId = imgMsg.MessageId
        });

        var lastTextMsg = await messagingClient.SendMessageAsync(new SendMessageGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            SenderId = user1.ToString("D"),
            ConversationId = conv1Id,
            Type = (int)ChatMessageType.Text,
            ContentText = "Original last message"
        });

        // Capture LastMessageAtUtc before edit
        var convListBeforeEdit = await messagingClient.GetConversationsAsync(new GetConversationsGrpcRequest
        {
            UserId = user1.ToString("D")
        });
        var conv1Before = Assert.Single(convListBeforeEdit.Items, c => c.Id == conv1Id);
        var originalLastMsgTimestamp = conv1Before.LastMessageAtUtc;

        await Task.Delay(50);

        // Edit the last message => preview updates, but LastMessageAtUtc MUST NOT change!
        await messagingClient.EditChatMessageAsync(new EditChatMessageGrpcRequest
        {
            EditorUserId = user1.ToString("D"),
            MessageId = lastTextMsg.MessageId,
            NewContentText = "Edited last message"
        });

        var convListAfterEdit = await messagingClient.GetConversationsAsync(new GetConversationsGrpcRequest
        {
            UserId = user1.ToString("D")
        });
        var conv1AfterEdit = Assert.Single(convListAfterEdit.Items, c => c.Id == conv1Id);
        Assert.Equal("Edited last message", conv1AfterEdit.LastMessagePreview);
        Assert.Equal(originalLastMsgTimestamp, conv1AfterEdit.LastMessageAtUtc);

        // user2 cannot delete user1's message in Direct Chat
        var unauthorizedDelEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.DeleteChatMessageAsync(new DeleteChatMessageGrpcRequest
            {
                ActorUserId = user2.ToString("D"),
                MessageId = lastTextMsg.MessageId
            }).ResponseAsync);
        AssertRpcError(unauthorizedDelEx, StatusCode.PermissionDenied, MessagingErrors.UnauthorizedMessageDelete.Code);

        // user1 deletes their last message => preview becomes "[Message deleted]" and LastMessageAtUtc stays unchanged
        await messagingClient.DeleteChatMessageAsync(new DeleteChatMessageGrpcRequest
        {
            ActorUserId = user1.ToString("D"),
            MessageId = lastTextMsg.MessageId
        });

        var convListAfterDelete = await messagingClient.GetConversationsAsync(new GetConversationsGrpcRequest
        {
            UserId = user1.ToString("D")
        });
        var conv1AfterDelete = Assert.Single(convListAfterDelete.Items, c => c.Id == conv1Id);
        Assert.Equal("[Message deleted]", conv1AfterDelete.LastMessagePreview);
        Assert.Equal(originalLastMsgTimestamp, conv1AfterDelete.LastMessageAtUtc);

        // Keyset Pagination across Conversations (PageSize = 1: Page 1 gets conv1, Page 2 gets message-less conv2!)
        var convPage1 = await messagingClient.GetConversationsAsync(new GetConversationsGrpcRequest
        {
            UserId = user1.ToString("D"),
            PageSize = 1
        });
        Assert.True(convPage1.HasMore);
        Assert.Equal(conv1Id, Assert.Single(convPage1.Items).Id);

        var convPage2 = await messagingClient.GetConversationsAsync(new GetConversationsGrpcRequest
        {
            UserId = user1.ToString("D"),
            Cursor = convPage1.NextCursor,
            PageSize = 1
        });
        Assert.False(convPage2.HasMore);
        Assert.Equal(conv2Id, Assert.Single(convPage2.Items).Id);

        // Keyset Pagination across Messages (PageSize = 1) + JSONB Attachment & PostGIS Location verification
        var msgPage1 = await messagingClient.GetConversationMessagesAsync(new GetConversationMessagesGrpcRequest
        {
            ConversationId = conv1Id,
            ViewerUserId = user1.ToString("D"),
            PageSize = 1
        });
        Assert.True(msgPage1.HasMore);
        var fetchedLocMsg = Assert.Single(msgPage1.Items);
        Assert.Equal(locMsg.MessageId, fetchedLocMsg.Id);
        Assert.Equal(35.6892, fetchedLocMsg.Latitude);
        Assert.Equal(51.3890, fetchedLocMsg.Longitude);
        Assert.Equal(imgMsg.MessageId, fetchedLocMsg.ReplyToMessageId);

        var msgPage2 = await messagingClient.GetConversationMessagesAsync(new GetConversationMessagesGrpcRequest
        {
            ConversationId = conv1Id,
            ViewerUserId = user1.ToString("D"),
            Cursor = msgPage1.NextCursor,
            PageSize = 1
        });
        Assert.False(msgPage2.HasMore);
        var fetchedImgMsg = Assert.Single(msgPage2.Items);
        Assert.Equal(imgMsg.MessageId, fetchedImgMsg.Id);
        Assert.NotNull(fetchedImgMsg.Attachment);
        Assert.Equal(assetId.ToString("D"), fetchedImgMsg.Attachment.AssetId);
        Assert.Equal("cafe.jpg", fetchedImgMsg.Attachment.FileName);
        Assert.Equal(1920, fetchedImgMsg.Attachment.Width);

        // Validation Guards: Tampered cursors and NaN coordinates must return 400 InvalidArgument
        var badConvCursorEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.GetConversationsAsync(new GetConversationsGrpcRequest
            {
                UserId = user1.ToString("D"),
                Cursor = "tampered-cursor-payload"
            }).ResponseAsync);
        AssertRpcError(badConvCursorEx, StatusCode.InvalidArgument, EkipErrors.InvalidCursor.Code);

        var badMsgCursorEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.GetConversationMessagesAsync(new GetConversationMessagesGrpcRequest
            {
                ConversationId = conv1Id,
                ViewerUserId = user1.ToString("D"),
                Cursor = "not-a-uuid"
            }).ResponseAsync);
        AssertRpcError(badMsgCursorEx, StatusCode.InvalidArgument, EkipErrors.InvalidCursor.Code);

        var nanLocEx = await Assert.ThrowsAsync<RpcException>(() =>
            messagingClient.SendMessageAsync(new SendMessageGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                SenderId = user1.ToString("D"),
                ConversationId = conv1Id,
                Type = (int)ChatMessageType.Location,
                Location = new GeoLocationGrpcInput { Latitude = double.NaN, Longitude = 51.0 }
            }).ResponseAsync);
        AssertRpcError(nanLocEx, StatusCode.InvalidArgument, LocationErrors.InvalidLatitude.Code);
    }
}