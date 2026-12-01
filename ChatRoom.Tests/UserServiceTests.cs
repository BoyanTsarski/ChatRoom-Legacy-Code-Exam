using System.Linq;
using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services;
using ChatRoom.Services.Contracts;
using ChatRoom.Services.Models.ChatRoom;

using Microsoft.EntityFrameworkCore;

using NUnit.Framework;

namespace ChatRoom.Tests
{
    [TestFixture]
    public class UserServiceTests : UnitTestsBase
    {
        private IUserService userService;

        [SetUp]
        public void SetUp()
        {
            this.userService = new UserService(this.dbContext);
        }

        private async Task<string[]> GetMemberIdsAsync(int chatRoomId)
        {
            using ApplicationDbContext context = this.testDb.CreateDbContext();

            return await context.ChatRoomsUsers
                .Where(cu => cu.ChatRoomId == chatRoomId)
                .Select(cu => cu.ChatUserId)
                .ToArrayAsync();
        }

        // ---------- Candidate lists ----------

        [Test]
        public async Task Test_GetUsersToAdd_ReturnsCorrectUsers()
        {
            // London has GuestUser and GuestUserTwo as members, so only Maria can be added
            UserFormModel model = await this.userService.GetUsersToAddAsync(this.testDb.LondonChatRoom.Id);

            Assert.That(model, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(model.Id, Is.EqualTo(this.testDb.LondonChatRoom.Id));
                Assert.That(model.RoomName, Is.EqualTo(this.testDb.LondonChatRoom.Name));
                Assert.That(model.Users.Select(u => u.Id), Is.EqualTo(new[] { this.testDb.UserMaria.Id }));
            });
        }

        [Test]
        public async Task Test_GetUsersToAdd_InvalidRoom_ReturnsNull()
        {
            UserFormModel model = await this.userService.GetUsersToAddAsync(-1);

            Assert.That(model, Is.Null);
        }

        [Test]
        public async Task Test_GetUsersToRemove_ReturnsCorrectUsers()
        {
            // London is owned by GuestUser; the owner is not offered for removal
            UserFormModel model = await this.userService.GetUsersToRemoveAsync(this.testDb.LondonChatRoom.Id);

            Assert.That(model, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(model.Id, Is.EqualTo(this.testDb.LondonChatRoom.Id));
                Assert.That(model.RoomName, Is.EqualTo(this.testDb.LondonChatRoom.Name));
                Assert.That(model.Users.Select(u => u.Id), Is.EqualTo(new[] { this.testDb.GuestUserTwo.Id }));
            });
        }

        [Test]
        public async Task Test_GetUsersToRemove_InvalidRoom_ReturnsNull()
        {
            UserFormModel model = await this.userService.GetUsersToRemoveAsync(-1);

            Assert.That(model, Is.Null);
        }

        [Test]
        public async Task Test_CandidateLists_UpdateAfterMembershipChange()
        {
            int londonId = this.testDb.LondonChatRoom.Id;

            await this.userService.AddUserToRoomAsync(londonId, this.testDb.UserMaria.Id, this.testDb.GuestUser.Id);

            UserFormModel toAdd = await this.userService.GetUsersToAddAsync(londonId);
            UserFormModel toRemove = await this.userService.GetUsersToRemoveAsync(londonId);

            Assert.Multiple(() =>
            {
                Assert.That(toAdd.Users, Is.Empty);
                Assert.That(toRemove.Users.Select(u => u.Id), Is.EquivalentTo(new[]
                {
                    this.testDb.GuestUserTwo.Id,
                    this.testDb.UserMaria.Id,
                }));
            });
        }

        // ---------- Adding users ----------

        [Test]
        public async Task Test_AddUserToRoom_AddsCorrectly()
        {
            int londonId = this.testDb.LondonChatRoom.Id;

            MembershipResult result = await this.userService
                .AddUserToRoomAsync(londonId, this.testDb.UserMaria.Id, this.testDb.GuestUser.Id);
            string[] memberIds = await this.GetMemberIdsAsync(londonId);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(MembershipResult.Success));
                Assert.That(memberIds, Is.EquivalentTo(new[]
                {
                    this.testDb.GuestUser.Id,
                    this.testDb.GuestUserTwo.Id,
                    this.testDb.UserMaria.Id,
                }));
            });
        }

        [Test]
        public async Task Test_AddUserToRoom_DuplicateMember_DoesNotAddTwice()
        {
            int londonId = this.testDb.LondonChatRoom.Id;
            string[] membersBefore = await this.GetMemberIdsAsync(londonId);

            MembershipResult result = await this.userService
                .AddUserToRoomAsync(londonId, this.testDb.GuestUserTwo.Id, this.testDb.GuestUser.Id);
            string[] membersAfter = await this.GetMemberIdsAsync(londonId);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(MembershipResult.AlreadyMember));
                Assert.That(membersAfter, Is.EquivalentTo(membersBefore));
                Assert.That(membersAfter.Count(id => id == this.testDb.GuestUserTwo.Id), Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Test_AddUserToRoom_InvalidRoom_ReturnsRoomNotFound()
        {
            int membershipsBefore = await this.dbContext.ChatRoomsUsers.CountAsync();

            MembershipResult result = await this.userService
                .AddUserToRoomAsync(-1, this.testDb.UserMaria.Id, this.testDb.GuestUser.Id);
            int membershipsAfter = await this.dbContext.ChatRoomsUsers.CountAsync();

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(MembershipResult.RoomNotFound));
                Assert.That(membershipsAfter, Is.EqualTo(membershipsBefore));
            });
        }

        [Test]
        public async Task Test_AddUserToRoom_InvalidUser_ReturnsUserNotFound()
        {
            int londonId = this.testDb.LondonChatRoom.Id;
            string[] membersBefore = await this.GetMemberIdsAsync(londonId);

            MembershipResult result = await this.userService
                .AddUserToRoomAsync(londonId, "missing-user-id", this.testDb.GuestUser.Id);
            string[] membersAfter = await this.GetMemberIdsAsync(londonId);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(MembershipResult.UserNotFound));
                Assert.That(membersAfter, Is.EquivalentTo(membersBefore));
            });
        }

        [Test]
        public async Task Test_AddUserToRoom_NonOwner_CannotAdd()
        {
            // GuestUserTwo is a member of London, but GuestUser owns it
            int londonId = this.testDb.LondonChatRoom.Id;

            MembershipResult result = await this.userService
                .AddUserToRoomAsync(londonId, this.testDb.UserMaria.Id, this.testDb.GuestUserTwo.Id);
            string[] membersAfter = await this.GetMemberIdsAsync(londonId);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(MembershipResult.NotOwner));
                Assert.That(membersAfter, Does.Not.Contain(this.testDb.UserMaria.Id));
            });
        }

        // ---------- Removing users ----------

        [Test]
        public async Task Test_RemoveUserFromRoom_RemovesCorrectly()
        {
            int londonId = this.testDb.LondonChatRoom.Id;

            MembershipResult result = await this.userService
                .RemoveUserFromRoomAsync(londonId, this.testDb.GuestUserTwo.Id, this.testDb.GuestUser.Id);
            string[] londonMembers = await this.GetMemberIdsAsync(londonId);
            string[] uniMembers = await this.GetMemberIdsAsync(this.testDb.UniChatRoom.Id);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(MembershipResult.Success));
                Assert.That(londonMembers, Is.EqualTo(new[] { this.testDb.GuestUser.Id }));
                // GuestUserTwo's membership in another room is untouched
                Assert.That(uniMembers, Does.Contain(this.testDb.GuestUserTwo.Id));
            });
        }

        [Test]
        public async Task Test_RemoveUserFromRoom_NotMember_ReturnsNotMember()
        {
            int londonId = this.testDb.LondonChatRoom.Id;
            string[] membersBefore = await this.GetMemberIdsAsync(londonId);

            MembershipResult result = await this.userService
                .RemoveUserFromRoomAsync(londonId, this.testDb.UserMaria.Id, this.testDb.GuestUser.Id);
            string[] membersAfter = await this.GetMemberIdsAsync(londonId);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(MembershipResult.NotMember));
                Assert.That(membersAfter, Is.EquivalentTo(membersBefore));
            });
        }

        [Test]
        public async Task Test_RemoveUserFromRoom_Owner_CannotBeRemoved()
        {
            int londonId = this.testDb.LondonChatRoom.Id;

            MembershipResult result = await this.userService
                .RemoveUserFromRoomAsync(londonId, this.testDb.GuestUser.Id, this.testDb.GuestUser.Id);
            string[] membersAfter = await this.GetMemberIdsAsync(londonId);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(MembershipResult.CannotRemoveOwner));
                Assert.That(membersAfter, Does.Contain(this.testDb.GuestUser.Id));
            });
        }

        [Test]
        public async Task Test_RemoveUserFromRoom_InvalidRoomOrUser_ReturnsNotFound()
        {
            int membershipsBefore = await this.dbContext.ChatRoomsUsers.CountAsync();

            MembershipResult invalidRoom = await this.userService
                .RemoveUserFromRoomAsync(-1, this.testDb.GuestUserTwo.Id, this.testDb.GuestUser.Id);
            MembershipResult invalidUser = await this.userService
                .RemoveUserFromRoomAsync(this.testDb.LondonChatRoom.Id, "missing-user-id", this.testDb.GuestUser.Id);
            int membershipsAfter = await this.dbContext.ChatRoomsUsers.CountAsync();

            Assert.Multiple(() =>
            {
                Assert.That(invalidRoom, Is.EqualTo(MembershipResult.RoomNotFound));
                Assert.That(invalidUser, Is.EqualTo(MembershipResult.UserNotFound));
                Assert.That(membershipsAfter, Is.EqualTo(membershipsBefore));
            });
        }

        [Test]
        public async Task Test_RemoveUserFromRoom_NonOwner_CannotRemove()
        {
            // GuestUser is a member of Uni, but GuestUserTwo owns it
            int uniId = this.testDb.UniChatRoom.Id;

            MembershipResult result = await this.userService
                .RemoveUserFromRoomAsync(uniId, this.testDb.GuestUserTwo.Id, this.testDb.GuestUser.Id);
            string[] membersAfter = await this.GetMemberIdsAsync(uniId);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(MembershipResult.NotOwner));
                Assert.That(membersAfter, Is.EquivalentTo(new[]
                {
                    this.testDb.GuestUser.Id,
                    this.testDb.GuestUserTwo.Id,
                }));
            });
        }
    }
}
