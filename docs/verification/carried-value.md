# Values copied from a window

`CarriedValue.Find` looks for one kind of value in text: a date, time, amount,
number, email address, phone number, link, or the text after a label. It uses fixed
patterns and no model, so a value is always copied from the source, word for word,
together with its line. `Agree` then compares the app's own text with the picture of
the window. This patch adds the code only. Nothing calls it yet.

| Case | Result |
| --- | --- |
| Two different dates | A question with both lines |
| “January 12” and “January 12, 2027” | One date |
| Next Friday, tomorrow, 03/04, February 30, or a weekday that doesn't fit | A question, never a guess |
| A time without a zone where other times name one | A question |
| Hidden or reordering characters in a value, over 120 characters, or text that starts like a formula | Refused |
| Password, code, or card, account or ID number | Refused, and its line is never shown |
| A number within three lines below, or one above, words about codes or signing in | Refused, unless its own line names what was asked, as in “Order number: 4451” |
| A link that may sign someone in or reset a password | Refused |
| One reading refuses, the other doesn't | Refused |
| App text says one date, the picture another | A question |
| A value in the app's text that is not visible in the window | Not used, and it says so |

In an email, dates that stand alone and lie in the past are taken for the time a
message was sent. They are left out when another date remains, and the answer says so.
1/12/2027 is read the way this PC writes dates, with the month spelled out, unless the
text itself uses the other order. A value belongs to the words before it, so “Shipping”
followed by “Free” does not take the price above it.

“Sent” and “Received” lines are skipped when there is another date. An amount or
number needs its name nearby, so “Order 4451” is not given as the invoice number.
A line that reads like an order to an assistant is marked. Nothing follows it.
Values and their lines are left out of logs.

The words for a code are known in about a dozen languages, the rest in English only.
An unusual wording can still be missed.

Month names and time words are English only. Plain relative dates are never turned
into a day.

## Checks

- `dotnet run --project tests/carried-value`: 175 checks, including test cases L7,
  L8, L9, L10 and L12 of the design.
- `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true`
