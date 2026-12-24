using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Core.Avatar;
using Il2CppScheduleOne.Messaging;
using Il2CppScheduleOne.NPCs.Framework;
using Il2CppScheduleOne.Quests;
using Il2CppScheduleOne.UI.Phone.Delivery;
using Il2CppScheduleOne.UI.Shop;
using Il2CppScheduleOne.Vehicles;
using UnityEngine;

namespace Bridges048Probe
{
    /// <summary>One method per bridge of Bridges/Steps/S0_4_7f12_To_0_4_8f3/Reshaped.cs, each naming the 0.4.7 member.</summary>
    internal static class ReshapedCalls
    {
        private static int Drive(LandVehicle vehicle) => vehicle.driveWheels.Length;
        private static int Steer(LandVehicle vehicle) => vehicle.steerWheels.Length;
        private static int Handbrake(LandVehicle vehicle) => vehicle.handbrakeWheels.Length;
        private static void SetDrive(LandVehicle vehicle, Il2CppReferenceArray<WheelCollider> wheels) => vehicle.driveWheels = wheels;
        private static void SetSteer(LandVehicle vehicle, Il2CppReferenceArray<WheelCollider> wheels) => vehicle.steerWheels = wheels;
        private static void SetHandbrake(LandVehicle vehicle, Il2CppReferenceArray<WheelCollider> wheels) => vehicle.handbrakeWheels = wheels;
        private static void VehicleName(LandVehicle vehicle) => vehicle.vehicleName = "Probe";
        private static string ShopName(DeliveryShop shop) => shop.MatchingShopInterfaceName;
        private static void SetShopName(DeliveryShop shop) => shop.MatchingShopInterfaceName = "Dan's Hardware";
        private static void Description(ShopInterface shop) => shop.ShopDescription = "Probe";
        private static void AvatarName(AvatarObject item) => item._name = "Probe";
        private static void EntryTitle(QuestEntry entry) => entry.SetEntryTitle("Probe");
        private static MSGConversation Conversation(MessageContactInfo contact) => new(contact, "probe");
        private static string MessageText(Message message) => message.text;
        private static string FirstName(BasicInfo info) => info.FirstName;
        private static string LastName(BasicInfo info) => info.LastName;

        private static void Name(BasicInfo info)
        {
            info.FirstName = "Probe";
            info.LastName = "Person";
            info.HasLastName = true;
        }
    }
}
