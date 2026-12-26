using FruitStore.Models;

namespace FruitStore.Interfaces;

/// <summary>
/// Builds a "ready for pickup" WhatsApp deep link for an order — never sends
/// anything itself. This project uses the free wa.me deep-link approach only
/// (no WhatsApp Business API / Cloud API / Twilio or any paid messaging
/// service): the generated URL simply opens WhatsApp with the customer's
/// number selected and the message pre-filled in the input box; a human
/// (the admin) still has to press Send inside WhatsApp themselves.
/// </summary>
public interface IWhatsAppMessageService
{
    /// <summary>
    /// Normalizes <paramref name="rawPhone"/> (as stored on the order — typically
    /// a local Egyptian number like "01012345678", but also accepts numbers
    /// already given with a country code, spaces, dashes, or a "+"/"00" prefix)
    /// into the digits-only international format wa.me requires (e.g. "201012345678").
    /// Returns null if the number doesn't look like a valid Egyptian mobile number.
    /// </summary>
    string? NormalizePhoneForWhatsApp(string? rawPhone);

    /// <summary>
    /// Builds the full, professional Arabic "ready for pickup" message for this
    /// order, using only real data already on the order (customer name, order
    /// number, product names/quantities, total price) — nothing hardcoded/invented.
    /// </summary>
    string BuildReadyForPickupMessage(Order order);

    /// <summary>
    /// Builds the final https://wa.me/{phone}?text={encodedMessage} URL for this
    /// order. Returns null (with a reason) if the phone number isn't usable, so
    /// the caller can show the admin a clear message instead of trying to open
    /// WhatsApp with bad data.
    /// </summary>
    (string? Url, string? FailReason) BuildReadyForPickupWhatsAppUrl(Order order);
}
