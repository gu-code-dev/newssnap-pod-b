using System;
using System.Collections.Generic;
using System.Text;

namespace NewsSnap.DataGen.Models;

public sealed class ReaderInteraction
{
    public int ReaderId { get; set; }
    public int ArticleId { get; set; }
    public bool IsLiked { get; set; }
    public bool IsBookmarked { get; set; }
}