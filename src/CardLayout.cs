using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace SellCheck {
// What is written on the card, from top to bottom. Each part draws itself at "y" and moves "y" down past it.
// The same code runs twice: once with draw = false, only to find out how tall the card has to be, and once to draw it.
partial class Card {
    Graphics g;
    bool draw;
    int cardX, cardWidth; // the card between its bronze rails
    int left, width;      // the part of it that holds text
    int y;

    // Returns the height of the whole picture.
    int LayOut(Graphics graphics, int w, bool drawing) {
        g = graphics;
        draw = drawing;
        cardX = Art.Px(Side);
        cardWidth = w;
        left = cardX + Zoom(14);
        width = w - Zoom(14) * 2;
        y = Art.Px(Above) + Zoom(9);
        listingsRow = recentLink = Rectangle.Empty;

        if (draw) DrawName();
        if (r.Act != "") ActionLine();
        if (r.Table.Count > 0) CurrencyTable();
        if (r.Act != "" && !more) return y + Art.Rail + Zoom(4); // the small card ends here

        if (r.Act != "") BaseAndSureness();
        Reasons();
        if (r.Craft != "") CraftTip();
        ListingsAndRecent();
        Rates();
        return y + Art.Rail;
    }

    // ---- The parts ----
    void DrawName() {
        string name = r.Title != "" ? r.Title : Sentence(r.Verdict);
        var plate = new RectangleF(Art.Px(50), Art.Px(43), Art.Px(212), Art.Px(37));
        var font = TextWidth(name, nameFont) <= plate.Width    ? nameFont
            : TextWidth(name, nameFontSmall) <= plate.Width    ? nameFontSmall
            : TextWidth(name, nameFontSmallest) <= plate.Width ? nameFontSmallest
                                                               : nameFontTwoLines;
        Art.Carved(g, name, font, r.Title != "" ? NameColor() : Art.Gold, plate);
    }
    // "Sell   2 divine", with the reason under it.
    void ActionLine() {
        var act = TextSize(r.Act, actionFont);
        float room = width - act.Width - 6 * zoom;
        // a long word and a long price share the line by writing "ex" for "exalted"
        string price = TextWidth(r.Big, priceFontSmall) <= room ? r.Big : r.Big.Replace(" exalted", " ex");
        var font = TextWidth(price, priceFont) <= room - 4 * zoom ? priceFont : priceFontSmall;
        Put(r.Act, actionFont, Art.ForAction(r.Act), left, y);
        var big = TextSize(price, font);
        // still too long: the price goes under the word
        if (price != "" && big.Width > room) {
            y += RoundUp(act.Height);
            PutRight(price, font, Fg, y);
            y += RoundUp(big.Height) + Zoom(1);
        } else {
            if (price != "") PutRight(price, font, Fg, y + (act.Height - big.Height) / 2);
            y += RoundUp(act.Height) + Zoom(1);
        }
        // Why, in a few words. Opened, the card lists it all.
        if (!more) Paragraph(r.Reason(s => TextWidth(s, textFont) <= width), textFont, Fg, 0);
        Paragraph(r.Why, textFont, r.Low ? Art.Bad : Dim, 0);
        // How to do it. Opened, the card has its own row for this.
        if (r.Act == "Check" && r.Url != "" && !more) Paragraph("Press again to see listings", textFont, Art.Link, 0);
        y += Zoom(8);
    }
    // What a currency is worth in the three main ones. The first row holds the headings.
    void CurrencyTable() {
        int columns = r.Table[0].Length, nameWidth = Zoom(62), rowHeight = Zoom(22);
        float columnWidth = (width - nameWidth) / (float)(columns - 1);
        for (int i = 0; i < r.Table.Count; i++) {
            var row = r.Table[i];
            bool head = i == 0;
            var font = head ? smallFont : textFont;
            float textY = y + (rowHeight - TextSize("1 is worth", font).Height) / 2;
            if (!head) {
                Fill(Art.Line, left, y, width, 1);
                Diamond(row[0] == "Divine"  ? Art.Divine
                        : row[0] == "Chaos" ? Art.Chaos
                                            : Art.Exalted,
                    left, y + rowHeight / 2f - 3.5f * zoom, 7 * zoom);
                Put(row[0], font, Fg, left + 14 * zoom, textY);
            }
            for (int c = 1; c < columns; c++)
                PutRight(row[c], font,
                    head                   ? Dim
                        : c == columns - 1 ? Art.Gold
                                           : Fg,
                    textY, left + nameWidth + columnWidth * (c - 1), columnWidth, rowHeight);
            y += rowHeight;
        }
        y += Zoom(9);
    }
    void BaseAndSureness() {
        Divider();
        y += Zoom(6);
        string name = r.Title != "" ? r.Base : "";
        // not when the line above already says it
        string sure = r.Act == "Check" || r.Why.StartsWith("Rough guess") ? "" : r.Sure;
        if (name == "" && sure == "") return;
        PutRight(sure, smallFont, SureColor(sure), y);
        // A long base name wraps before it runs into the words on the right.
        float room = sure == "" ? width : width - TextWidth(sure, smallFont) - 10 * zoom;
        Paragraph(name == "" ? " " : name, smallFont, Dim, 5, 0, room);
    }
    // The good and bad things about the item, with a small + or - in front.
    void Reasons() {
        foreach (var line in r.Lines) {
            if (r.Wait && r.Act != "" && line.Kind == 'w') continue; // already said at the top
            bool note = line.Kind == 'i' || line.Kind == 'w';
            if (!note) Sign(line.Kind == '+');
            Paragraph(line.Text, textFont, note ? Dim : Fg, 4, note ? 0 : Zoom(16));
        }
        y += Zoom(6);
    }
    void CraftTip() {
        Divider();
        y += Zoom(6);
        int indent = RoundUp(TextWidth("Craft", labelFont) + 12 * zoom);
        Put("Craft", labelFont, r.CraftYes ? Art.Good : Dim, left, y);
        Paragraph(r.Craft, textFont, Fg, 0, indent);
        Paragraph(r.CraftSub, smallFont, Dim, 6, indent);
    }
    // "See matching listings", and under it where the price came from and "Recent checks".
    void ListingsAndRecent() {
        Divider();
        if (r.Url != "") {
            listingsRow = new Rectangle(cardX + Art.Rail, y, cardWidth - Art.Rail * 2, Zoom(32));
            if (overListings) Fill(Color.FromArgb(44, 34, 20), listingsRow.X, listingsRow.Y, listingsRow.Width, listingsRow.Height);
            y += Zoom(7);
            PutRight("press again", smallFont, Dim, y + 2 * zoom);
            Paragraph("See matching listings", textFont, overListings ? Fg : Art.Link, 0);
            y = listingsRow.Bottom;
        } else {
            y += Zoom(6);
        }
        string link = r.Link != "" ? r.Link : "Recent checks";
        var size = TextSize(link, smallFont);
        recentLink = new Rectangle(left + width - (int)size.Width - Zoom(6), y - Zoom(3), (int)size.Width + Zoom(14),
            (int)size.Height + Zoom(6)); // a little bigger than the words, so it's easy to hit
        PutRight(link, smallFont, overRecent ? Fg : r.Link != "" ? Art.Link : Dim, y);
        Paragraph(r.Source == "" ? " " : r.Source, smallFont, Dim, 6);
    }
    // "1 Div = 24 Chaos      1 Chaos = 12 Ex"
    void Rates() {
        var pb = Book == null ? null : Book();
        if (r.Gear || pb == null || pb.DivEx <= 0 || pb.ChaosEx <= 0) return;
        double divine = pb.DivEx / pb.ChaosEx, chaos = pb.ChaosEx, hoursOld = (DateTime.Now - pb.RatesAt).TotalHours;
        bool stale = hoursOld > 3;
        string a = "1 Div = " + PriceBook.Short(divine) + " Chaos";
        string b = "1 Chaos = " + PriceBook.Short(chaos) + " Ex";
        float dot = 7 * zoom, bWidth = TextWidth(b, smallFont);
        // long numbers would run into each other, so the second rate drops to its own line
        bool two = TextWidth(a, smallFont) + bWidth + 2 * dot + 23 * zoom > width;
        int top = y, line = RoundUp(TextSize("1 Divine", smallFont).Height), rows = (two ? 2 : 1) + (stale ? 1 : 0),
            height = line * rows + Zoom(9);
        Fill(Strip, cardX + Art.Rail, top, cardWidth - Art.Rail * 2, height);
        Divider();
        float textY = top + 5 * zoom, dotY = textY + line / 2f - dot / 2;
        var color = Color.FromArgb(179, 166, 141);
        Diamond(Art.Divine, left, dotY, dot);
        Diamond(Art.Chaos, two ? left : left + width - bWidth - dot - 6 * zoom, dotY + (two ? line : 0), dot);
        Put(a, smallFont, color, left + dot + 7 * zoom, textY);
        Put(b, smallFont, color, two ? left + dot + 7 * zoom : left + width - bWidth, textY + (two ? line : 0));
        if (stale) Put((int)hoursOld + " hours ago", smallFont, Art.Care, left, textY + line * (two ? 2 : 1));
        y = top + height;
    }

    // ---- The tools they use. None of them does anything while only measuring. ----
    int Zoom(double v) { return (int)(v * zoom); }
    static int RoundUp(double v) { return (int)Math.Ceiling(v); }
    void Put(string s, Font f, Color c, float x, float at) {
        if (draw) using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, at, Tight);
    }
    void PutRight(string s, Font f, Color c, float at) { PutRight(s, f, c, at, left, width, 40 * zoom); }
    void PutRight(string s, Font f, Color c, float at, float x, float w, float h) {
        if (draw) using (var b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(x, at, w, h), RightAligned);
    }
    // Text that wraps. gap: the space under it. room: how wide it may get, if not the whole card.
    void Paragraph(string s, Font f, Color c, int gap, int indent = 0, float room = 0) {
        if (s == "") return;
        if (room <= 0) room = width - indent;
        var size = TextSize(s, f, room);
        if (draw) using (var b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(left + indent, y, room, size.Height + 2), Tight);
        y += RoundUp(size.Height) + Zoom(gap);
    }
    void Fill(Color c, float x, float at, float w, float h) {
        if (draw) using (var b = new SolidBrush(c)) g.FillRectangle(b, x, at, w, h);
    }
    void Divider() {
        Fill(Rule, left, y, width, 1);
        y += 1;
    }
    void Diamond(Color c, float x, float at, float size) {
        if (!draw) return;
        x = (int)x;
        at = (int)at;
        size = (int)size + 1;
        float half = size / 2;
        using (var b = new SolidBrush(c)) g.FillPolygon(b,
            new[] { new PointF(x + half, at), new PointF(x + size, at + half), new PointF(x + half, at + size), new PointF(x, at + half) });
    }
    // A + or - made of whole pixels, so it stays sharp at every size.
    void Sign(bool plus) {
        if (!draw) return;
        int arm = Art.Px(4), thick = Math.Max(2, Art.Px(1.6)), top = y + Art.Px(9);
        var was = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        using (var b = new SolidBrush(plus ? Art.Good : Art.Bad)) {
            g.FillRectangle(b, left, top, arm * 2 + thick % 2, thick);
            if (plus) g.FillRectangle(b, left + arm - thick / 2, top + thick / 2 - arm, thick, arm * 2);
        }
        g.SmoothingMode = was;
    }

    // Measuring text is slow, and every card is measured before it's drawn, so sizes are remembered.
    readonly Dictionary<string, SizeF> sizes = new Dictionary<string, SizeF>();
    float TextWidth(string s, Font f) { return TextSize(s, f).Width; }
    SizeF TextSize(string s, Font f, float room = 9999) {
        string k = s + "\n" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(f) + "\n" + room;
        SizeF z;
        if (!sizes.TryGetValue(k, out z)) {
            if (sizes.Count > 400) sizes.Clear();
            sizes[k] = z = g.MeasureString(s, f, (int)room, Tight);
        }
        return z;
    }
}
}
