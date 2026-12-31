using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Menu names of programs that tell the entries of a closed menu to nobody. One line is one entry with its menus, divided by tabs.</summary>
internal static class MenuBook
{
    internal static string[][] Of(string process,string title)=>
        (process switch{"obs64"=>Obs,_ when process.StartsWith("gimp",StringComparison.Ordinal)=>Gimp,"soffice.bin" when Regex.IsMatch(title,@"[-\u2013\u2014] LibreOffice Writer$")=>Writer,_=>""}).Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(l=>l.TrimEnd('\r').Split('\t')).ToArray();
    // OBS Studio 32, GIMP 3 and LibreOffice Writer 26, from the programs' own menus.
    const string Obs="""
File	Show Recordings
File	Remux Recordings
File	Settings
File	Show Settings Folder
File	Show Profile Folder
File	Exit
Edit	Undo
Edit	Redo
Edit	Copy
Edit	Paste (Reference)
Edit	Paste (Duplicate)
Edit	Copy Filters
Edit	Paste Filters
Edit	Transform	Edit Transform
Edit	Transform	Copy Transform
Edit	Transform	Paste Transform
Edit	Transform	Reset Transform
Edit	Transform	Rotate 90 degrees CW
Edit	Transform	Rotate 90 degrees CCW
Edit	Transform	Rotate 180 degrees
Edit	Transform	Flip Horizontal
Edit	Transform	Flip Vertical
Edit	Transform	Fit to screen
Edit	Transform	Stretch to screen
Edit	Transform	Center to screen
Edit	Transform	Center Vertically
Edit	Transform	Center Horizontally
Edit	Order	Move Up
Edit	Order	Move Down
Edit	Order	Move to Top
Edit	Order	Move to Bottom
Edit	Preview Scaling	Scale to Window
Edit	Preview Scaling	Canvas (%1x%2)
Edit	Preview Scaling	Output (%1x%2)
Edit	Preview Scaling	Zoom In
Edit	Preview Scaling	Zoom Out
Edit	Preview Scaling	Reset Zoom
Edit	Lock Preview
Edit	Advanced Audio Properties
View	Reset UI
View	Fullscreen Interface
View	Scene List Mode	List
View	Scene List Mode	Grid
View	Dock Toolbars
View	Source Toolbar
View	Source Icons
View	Status Bar
View	Stats
View	Always On Top
Docks	Lock Docks
Docks	Full-Height Docks
Docks	Reset Docks
Profile	New
Profile	Duplicate
Profile	Rename
Profile	Remove
Profile	Import
Profile	Export
Scene Collection	New
Scene Collection	Duplicate
Scene Collection	Rename
Scene Collection	Remove
Scene Collection	Import
Scene Collection	Export
Scene Collection	Check for Missing Files
Scene Collection	Reset Base Resolution
Tools	Auto-Configuration Wizard
Tools	Idian Playground
Tools	Plugin Manager
Help	Help Portal
Help	Visit Website
Help	Join Discord Server
Help	Log Files	Show Log Files
Help	Log Files	Upload Current Log File
Help	Log Files	Upload Previous Log File
Help	Log Files	View Current Log
Help	Crash Reports	Show Crash Reports
Help	Crash Reports	Upload Previous Crash Report
Help	Check File Integrity
Help	Check For Updates
Help	Restart in Safe Mode
Help	Review App Permissions
Help	What's New
Help	Release Notes
Help	About
""";
    const string Writer="""
File	New Document
File	Open
File	Open Remote
File	Recent Documents
File	Close
File	Wizards
File	Templates	Edit Template
File	Templates	Save as Template
File	Templates	Templates
File	Compare
File	Merge
File	Reload
File	Versions
File	Save
File	Save As
File	Save Remote
File	Save a Copy
File	Save All
File	Check Out
File	Cancel Checkout
File	Check In
File	Export
File	Export As	Export as PDF
File	Export As	Export Directly as PDF
File	Export As	EPUB
File	Export As	EPUB
File	Send	Email
File	Send	Email as OpenDocument Format
File	Send	Email as Microsoft Format
File	Send	Email as PDF
File	Send	Send via Bluetooth
File	Send	Create Master Document
File	Send	Create HTML Document
File	Send	Outline to Presentation
File	Send	Outline to Clipboard
File	Send	Create AutoAbstract
File	Send	AutoAbstract to Presentation
File	Preview in Web Browser
File	Print Preview
File	Print
File	Printer Settings
File	Properties
File	Digital Signatures	Digital Signatures
File	Digital Signatures	Sign Existing PDF
File	Exit
Edit	Undo
Edit	Redo
Edit	Repeat
Edit	Cut
Edit	Copy
Edit	Paste
Edit	Paste Special	Paste Unformatted Text
Edit	Paste Special	Paste Special
Edit	Paste Special	Paste as Nested Table
Edit	Paste Special	Paste as Rows Above
Edit	Paste Special	Paste as Columns Before
Edit	Select All
Edit	Selection Mode	Standard
Edit	Selection Mode	Block Area
Edit	Select Text
Edit	Find and Replace
Edit	Go to Page
Edit	Track Changes	Record
Edit	Track Changes	Show Tracked Changes
Edit	Track Changes	Manage
Edit	Track Changes	Previous
Edit	Track Changes	Next
Edit	Track Changes	Accept
Edit	Track Changes	Accept and Move to Next
Edit	Track Changes	Accept All
Edit	Track Changes	Reject
Edit	Track Changes	Reject and Move to Next
Edit	Track Changes	Reject All
Edit	Track Changes	Reject but Track
Edit	Track Changes	Reject but Track and Move to Next
Edit	Track Changes	Reject but Track All
Edit	Track Changes	Comment
Edit	Track Changes	Protect
Edit	Comment	Reply Comment
Edit	Comment	Resolved
Edit	Comment	Resolved Thread
Edit	Comment	Promote Comment To Root
Edit	Comment	Delete Comment
Edit	Comment	Delete Comment Thread
Edit	Comment	Delete All Comments by This Author
Edit	Comment	Delete All Comments
Edit	Hyperlink
Edit	Reference	Footnote or Endnote
Edit	Reference	Edit Index Entry
Edit	Reference	Citation
Edit	Fields
Edit	External Links
Edit	OLE Object
Edit	Exchange Database
Edit	Toggle Direct Cursor Mode
Edit	Edit Mode
View	Normal View
View	Web View
View	Draft View
View	Page Layout	Single Page per Row
View	Page Layout	Multiple Pages per Row
View	Page Layout	Book View
View	User Interface
View	Toolbars
View	Status Bar
View	Rulers	Rulers
View	Rulers	Vertical Ruler
View	Scrollbars	Horizontal Scroll Bar
View	Scrollbars	Vertical Scroll Bar
View	Grids and Helplines	Grid
View	Grids and Helplines	Snap to Grid
View	Grids and Helplines	Helplines While Moving
View	Grids and Helplines	Display Baseline Grid
View	Formatting Marks
View	Show Boundaries
View	View Images and Charts
View	Show Whitespace
View	Show Tracked Changes
View	Show Comments
View	Show resolved comments
View	Field Shadings
View	Field Names
View	Field Hidden Paragraphs
View	Sidebar
View	Styles
View	Gallery
View	Navigator
View	Data Sources
View	Full Screen
View	Zoom	Entire Page
View	Zoom	Page Width
View	Zoom	Optimal
View	Zoom	50%
View	Zoom	75%
View	Zoom	100%
View	Zoom	150%
View	Zoom	200%
View	Zoom	Zoom
Insert	Page Break
Insert	More Breaks	Insert Manual Row Break
Insert	More Breaks	Insert Column Break
Insert	More Breaks	Insert Landscape Page Break
Insert	More Breaks	Manual Break
Insert	Image
Insert	Chart
Insert	Media	Gallery
Insert	Media	Scan	Select Source
Insert	Media	Scan	Request
Insert	Media	Media
Insert	OLE Object	Formula Object
Insert	OLE Object	QR and Barcode
Insert	OLE Object	Insert OLE Object
Insert	Shape	Line	Line
Insert	Shape	Line	Freeform Line
Insert	Shape	Line	Freeform Line, Filled
Insert	Shape	Line	Curve
Insert	Shape	Line	Curve, Filled
Insert	Shape	Line	Polygon
Insert	Shape	Line	Polygon (45°)
Insert	Shape	Line	Polygon (45°), Filled
Insert	Shape	Connectors
Insert	Shape	Basic Shapes
Insert	Shape	Arrow Shapes
Insert	Shape	Symbol Shapes
Insert	Shape	Star Shapes
Insert	Shape	Callout Shapes
Insert	Shape	Flowchart Shapes
Insert	Content from Document
Insert	Text Box
Insert	Comment
Insert	Frame	Insert Frame Interactively
Insert	Frame	Frame
Insert	Fontwork
Insert	Caption
Insert	Hyperlink
Insert	Bookmark
Insert	Cross-reference
Insert	Special Character
Insert	Formatting Mark	Insert No-break Space
Insert	Formatting Mark	Insert Non-breaking Hyphen
Insert	Formatting Mark	Insert Soft Hyphen
Insert	Formatting Mark	Insert Narrow No-break Space
Insert	Formatting Mark	Insert Zero-width Space
Insert	Formatting Mark	Insert Word Joiner
Insert	Formatting Mark	Insert Left-to-Right Mark
Insert	Formatting Mark	Insert Right-to-Left Mark
Insert	Footnote and Endnote	Footnote
Insert	Footnote and Endnote	Endnote
Insert	Footnote and Endnote	Insert Special Footnote/Endnote
Insert	Table of Contents and Index	Table of Contents
Insert	Table of Contents and Index	Insert Index Entry
Insert	Table of Contents and Index	Citation
Insert	Page Number
Insert	Field
Insert	Header and Footer	Header
Insert	Header and Footer	Footer
Insert	Envelope
Insert	Signature Line
Format	Text	Bold
Format	Text	Italic
Format	Text	Single Underline
Format	Text	Double Underline
Format	Text	Strikethrough
Format	Text	Overline
Format	Text	Superscript
Format	Text	Subscript
Format	Text	Shadow
Format	Text	Outline Font Effect
Format	Text	Increase
Format	Text	Decrease
Format	Text	UPPERCASE
Format	Text	lowercase
Format	Text	Cycle Case
Format	Text	Sentence case
Format	Text	Capitalize Every Word
Format	Text	tOGGLE cASE
Format	Text	Small capitals
Format	Text	Half-width
Format	Text	Full-width
Format	Text	Hiragana
Format	Text	Katakana
Format	Spacing	Line Spacing: 1
Format	Spacing	Line Spacing: 1.15
Format	Spacing	Line Spacing: 1.5
Format	Spacing	Line Spacing: 2
Format	Spacing	Increase
Format	Spacing	Decrease
Format	Spacing	Increase
Format	Spacing	Decrease
Format	Align Text	Start
Format	Align Text	Centered
Format	Align Text	End
Format	Align Text	Justified
Format	Align Text	Left
Format	Align Text	Right
Format	Align Text	Top
Format	Align Text	Center
Format	Align Text	Bottom
Format	Clone Formatting
Format	Clear Direct Formatting
Format	Spotlight	Spotlight Character Direct Formatting
Format	Spotlight	Spotlight Paragraph Styles
Format	Spotlight	Spotlight Character Styles
Format	Character
Format	Paragraph
Format	Lists	No List
Format	Lists	Unordered List
Format	Lists	Ordered List
Format	Lists	Demote Outline Level
Format	Lists	Promote Outline Level
Format	Lists	Demote Outline Level with Subpoints
Format	Lists	Promote Outline Level with Subpoints
Format	Lists	Move Item Down
Format	Lists	Move Item Up
Format	Lists	Move Item Down with Subpoints
Format	Lists	Move Item Up with Subpoints
Format	Lists	Insert Unnumbered Entry
Format	Lists	Restart Numbering
Format	Lists	Add to List
Format	Lists	To Next Paragraph in Level
Format	Lists	To Previous Paragraph in Level
Format	Bullets and Numbering
Format	Theme
Format	Page Style
Format	Title Page
Format	Comments
Format	Asian Phonetic Guide
Format	Columns
Format	Watermark
Format	Sections
Format	Image	Crop
Format	Image	Edit with External Tool
Format	Image	Replace Image
Format	Image	Compress Image
Format	Image	Save Image
Format	Image	Filter	Aging
Format	Image	Filter	Charcoal Sketch
Format	Image	Filter	Invert
Format	Image	Filter	Mosaic
Format	Image	Filter	Pop Art
Format	Image	Filter	Posterize
Format	Image	Filter	Relief
Format	Image	Filter	Remove Noise
Format	Image	Filter	Sharpen
Format	Image	Filter	Smooth
Format	Image	Filter	Solarization
Format	Image	Color
Format	Image	Image Properties
Format	Image	Graphic Size Check
Format	Text Box and Shape	Position and Size
Format	Text Box and Shape	Line
Format	Text Box and Shape	Connector Attributes
Format	Text Box and Shape	Area
Format	Text Box and Shape	Text Attributes
Format	Text Box and Shape	Text along Path
Format	Frame and Object	Link Frames
Format	Frame and Object	Unlink Frames
Format	Frame and Object	Frame or Object Properties
Format	Name
Format	Alt Text
Format	Anchor
Format	Wrap	None
Format	Wrap	Parallel
Format	Wrap	Optimal
Format	Wrap	Before
Format	Wrap	After
Format	Wrap	Through
Format	Wrap	In Background
Format	Wrap	Wrap Contour On
Format	Wrap	Edit Contour
Format	Wrap	Wrap First Paragraph
Format	Wrap	Text Wrap
Format	Arrange	Bring to Front
Format	Arrange	Forward One
Format	Arrange	Back One
Format	Arrange	Send to Back
Format	Arrange	To Foreground
Format	Arrange	To Background
Format	Rotate or Flip	Rotate
Format	Rotate or Flip	Rotate 90° Left
Format	Rotate or Flip	Rotate 90° Right
Format	Rotate or Flip	Rotate 180°
Format	Rotate or Flip	Reset Rotation
Format	Rotate or Flip	Flip Vertically
Format	Rotate or Flip	Flip Horizontally
Format	Group Shapes	Group
Format	Group Shapes	Ungroup
Format	Group Shapes	Enter Group
Format	Group Shapes	Exit Group
Styles	Body Text
Styles	Title
Styles	Subtitle
Styles	Heading 1
Styles	Heading 2
Styles	Heading 3
Styles	Block Quotation
Styles	Preformatted Text
Styles	Horizontal Line
Styles	No Character Style
Styles	Emphasis
Styles	Strong Emphasis
Styles	Quotation
Styles	Source Text
Styles	No List
Styles	Bullet • List Style
Styles	Numbering 123 List Style
Styles	Numbering ABC List Style
Styles	Numbering abc List Style
Styles	Numbering IVX List Style
Styles	Numbering ivx List Style
Styles	Edit
Styles	Update
Styles	New Style from Selection
Styles	Load Styles from Template
Styles	Styles
Table	Insert Table
Table	Insert	Insert Rows Above
Table	Insert	Insert Rows Below
Table	Insert	Rows
Table	Insert	Insert Columns Before
Table	Insert	Insert Columns After
Table	Insert	Columns
Table	Delete	Delete Rows
Table	Delete	Delete Columns
Table	Delete	Delete Table
Table	Select	Select Cell
Table	Select	Select Row
Table	Select	Select Column
Table	Select	Select Table
Table	Size	Row Height
Table	Size	Minimal Row Height
Table	Size	Optimal Row Height
Table	Size	Distribute Rows Evenly
Table	Size	Column Width
Table	Size	Minimal Column Width
Table	Size	Optimal Column Width
Table	Size	Distribute Columns Evenly
Table	Merge Cells
Table	Split Cells
Table	Merge Table
Table	Split Table
Table	Protect Cells
Table	Unprotect Cells
Table	AutoFormat Styles
Table	Number Format
Table	Number Recognition
Table	Header Rows Repeat Across Pages
Table	Row to Break Across Pages
Table	Convert	Text to Table
Table	Convert	Table to Text
Table	Edit Formula
Table	Sort
Table	Properties
Form	Design Mode
Form	Control Wizards
Form	Label
Form	Text Box
Form	Check Box
Form	Option Button
Form	List Box
Form	Combo Box
Form	Push Button
Form	Image Button
Form	Formatted Field
Form	More Fields	Date Field
Form	More Fields	Time Field
Form	More Fields	Numerical Field
Form	More Fields	Currency Field
Form	More Fields	Pattern Field
Form	Group Box
Form	Image Control
Form	File Selection
Form	Table Control
Form	Navigation Bar
Form	Control Properties
Form	Form Properties
Form	Form Navigator
Form	Activation Order
Form	Open in Design Mode
Form	Automatic Control Focus
Form	Content Controls	Rich Text Content Control
Form	Content Controls	Plain Text Content Control
Form	Content Controls	Picture Content Control
Form	Content Controls	Check Box Content Control
Form	Content Controls	Combo Box Content Control
Form	Content Controls	Drop-Down List Content Control
Form	Content Controls	Date Content Control
Form	Content Controls	Content Control Properties
Tools	Spelling
Tools	Automatic Spell Checking
Tools	Thesaurus
Tools	Language	For Selection
Tools	Language	For Paragraph
Tools	Language	For All Text
Tools	Language	Hyphenation
Tools	Language	Chinese Conversion
Tools	Language	Hangul/Hanja Conversion
Tools	Language	More Dictionaries Online
Tools	AutoCorrect Options
Tools	Word Count
Tools	Accessibility Check
Tools	Automatic Accessibility Checking
Tools	AutoCorrect	While Typing
Tools	AutoCorrect	Apply
Tools	AutoCorrect	Apply and Edit Changes
Tools	AutoCorrect	AutoCorrect Options
Tools	AutoText
Tools	ImageMap
Tools	Redact
Tools	Auto-Redact
Tools	Heading Numbering
Tools	Line Numbering
Tools	Footnote/Endnote Settings
Tools	Mail Merge Wizard
Tools	Bibliography Database
Tools	Address Book Source
Tools	Update	Update All
Tools	Update	Page Formatting
Tools	Update	Update Selected Field
Tools	Update	Convert Field To Text
Tools	Update	Update Fields
Tools	Update	Update All
Tools	Update	Update Index
Tools	Update	Links
Tools	Update	Charts
Tools	Protect Document	Protect Fields
Tools	Protect Document	Protect Bookmarks
Tools	Calculate
Tools	Sort
Tools	Macros	Macro Manager
Tools	Macros	Record Macro
Tools	Macros	Run Macro
Tools	Macros	Edit Macros
Tools	Macros	Organize Macros
Tools	Macros	Digital Signature
Tools	Macros	Organize Dialogs
Tools	Development Tools
Tools	XML Filter Settings
Tools	Extensions
Tools	Customize
Tools	Options
Window	New Window
Window	Close Window
Help	%PRODUCTNAME Help
Help	What's This?
Help	User Guides
Help	Tip of the day
Help	Search Commands
Help	Get Help Online
Help	Restart in Troubleshoot Mode
Help	Get Involved
Help	Donate to LibreOffice
Help	License Information
Help	About %PRODUCTNAME
""";
    const string Gimp="""
File	New...
File	Open...
File	Open as Layers...
File	Open Location...
File	Save
File	Save As...
File	Save a Copy...
File	Export
File	Export As...
File	Print...
File	Properties
Edit	Undo
Edit	Redo
Edit	Undo History
Edit	Cut
Edit	Copy
Edit	Copy Visible
Edit	Paste
Edit	Paste in Place
Edit	Fill with FG Color
Edit	Fill with BG Color
Edit	Fill with Pattern
Edit	Stroke Selection...
Edit	Preferences
Edit	Input Devices
Edit	Keyboard Shortcuts
Edit	Units
Select	All
Select	None
Select	Invert
Select	Float
Select	By Color
Select	From Path
Select	Feather...
Select	Sharpen
Select	Shrink...
Select	Grow...
Select	Border...
Select	Distort...
Select	Rounded Rectangle...
Select	Save to Channel
View	New View
View	Show All
View	Center Image in Window
View	Shrink Wrap
View	Fullscreen
View	Show Selection
View	Show Layer Boundary
View	Show Guides
View	Show Grid
View	Show Sample Points
View	Snap to Guides
View	Snap to Grid
View	Snap to Canvas Edges
View	Show Menubar
View	Show Rulers
View	Show Scrollbars
View	Show Statusbar
View	Zoom	Zoom Out
View	Zoom	Zoom In
View	Zoom	Fit Image in Window
View	Zoom	Fill Window
View	Zoom	Zoom to Selection
Image	Duplicate
Image	Canvas Size...
Image	Fit Canvas to Layers
Image	Fit Canvas to Selection
Image	Print Size...
Image	Scale Image...
Image	Crop to Selection
Image	Crop to Content
Image	Slice Using Guides
Image	Merge Visible Layers...
Image	Flatten Image
Image	Align Visible Layers...
Image	Configure Grid...
Image	Image Properties
Image	Mode	RGB
Image	Mode	Grayscale
Image	Mode	Indexed...
Image	Transform	Flip Horizontally
Image	Transform	Flip Vertically
Image	Transform	Rotate 90° clockwise
Image	Transform	Rotate 90° counter-clockwise
Image	Transform	Rotate 180°
Image	Transform	Arbitrary Rotation...
Layer	New Layer...
Layer	New from Visible
Layer	New Layer Group
Layer	Duplicate Layers
Layer	Anchor
Layer	Merge Down
Layer	Layer Boundary Size...
Layer	Layers to Image Size
Layer	Scale Layer...
Layer	Crop to Selection
Layer	Crop to Content
Layer	Transparency	Add Alpha Channel
Layer	Transparency	Color to Alpha...
Layer	Transparency	Semi-Flatten...
Layer	Transparency	Threshold Alpha...
Layer	Transparency	Alpha to Selection
Layer	Transform	Flip Horizontally
Layer	Transform	Flip Vertically
Layer	Transform	Rotate 90° clockwise
Layer	Transform	Rotate 90° counter-clockwise
Layer	Transform	Rotate 180°
Colors	Color Balance...
Colors	Color Temperature...
Colors	Hue-Chroma...
Colors	Hue-Saturation...
Colors	Saturation...
Colors	Exposure...
Colors	Shadows-Highlights...
Colors	Brightness-Contrast...
Colors	Levels...
Colors	Curves...
Colors	Invert
Colors	Linear Invert
Colors	Value Invert
Colors	Threshold...
Colors	Colorize...
Colors	Posterize...
Colors	Color to Alpha...
Colors	Dither...
Colors	Auto	Equalize
Colors	Auto	White Balance
Colors	Auto	Stretch Contrast...
Colors	Auto	Stretch Contrast HSV
Colors	Auto	Color Enhance
Colors	Desaturate	Color to Gray...
Colors	Desaturate	Desaturate...
Colors	Desaturate	Mono Mixer...
Colors	Desaturate	Sepia...
Tools	Text
Tools	Bucket Fill
Tools	Gradient
Tools	Color Picker
Tools	Zoom
Tools	Measure
Tools	Paths
Tools	Toolbox
Tools	Default Colors
Tools	Swap Colors
Tools	Selection Tools	Rectangle Select
Tools	Selection Tools	Ellipse Select
Tools	Selection Tools	Free Select
Tools	Selection Tools	Foreground Select
Tools	Selection Tools	Fuzzy Select
Tools	Selection Tools	By Color Select
Tools	Selection Tools	Scissors Select
Tools	Paint Tools	Pencil
Tools	Paint Tools	Paintbrush
Tools	Paint Tools	Eraser
Tools	Paint Tools	Airbrush
Tools	Paint Tools	Ink
Tools	Paint Tools	MyPaint Brush
Tools	Paint Tools	Clone
Tools	Paint Tools	Heal
Tools	Paint Tools	Perspective Clone
Tools	Paint Tools	Blur / Sharpen
Tools	Paint Tools	Smudge
Tools	Paint Tools	Dodge / Burn
Tools	Transform Tools	Align and Distribute
Tools	Transform Tools	Move
Tools	Transform Tools	Crop
Tools	Transform Tools	Rotate
Tools	Transform Tools	Scale
Tools	Transform Tools	Shear
Tools	Transform Tools	Perspective
Tools	Transform Tools	Flip
Tools	Transform Tools	Cage Transform
Tools	Transform Tools	Warp Transform
Filters	Blur	Focus Blur...
Filters	Blur	Gaussian Blur...
Filters	Blur	Lens Blur...
Filters	Blur	Mean Curvature Blur...
Filters	Blur	Median Blur...
Filters	Blur	Pixelize...
Filters	Blur	Selective Gaussian Blur...
Filters	Blur	Circular Motion Blur...
Filters	Blur	Linear Motion Blur...
Filters	Blur	Zoom Motion Blur...
Filters	Blur	Tileable Blur...
Filters	Enhance	High Pass...
Filters	Enhance	Noise Reduction...
Filters	Enhance	Red Eye Removal...
Filters	Enhance	Sharpen (Unsharp Mask)...
Filters	Enhance	Despeckle...
Filters	Enhance	Destripe...
Filters	Distorts	Emboss...
Filters	Distorts	Engrave...
Filters	Distorts	Lens Distortion...
Filters	Distorts	Mosaic...
Filters	Distorts	Ripple...
Filters	Distorts	Waves...
Filters	Distorts	Whirl and Pinch...
Filters	Distorts	Wind...
Filters	Distorts	Page Curl...
Filters	Distorts	Newsprint...
Filters	Light and Shadow	Bloom...
Filters	Light and Shadow	Supernova...
Filters	Light and Shadow	Lens Flare...
Filters	Light and Shadow	Drop Shadow...
Filters	Light and Shadow	Vignette...
Filters	Light and Shadow	Long Shadow...
Filters	Edge-Detect	Edge...
Filters	Edge-Detect	Neon...
Filters	Edge-Detect	Sobel...
Filters	Edge-Detect	Difference of Gaussians...
Filters	Artistic	Apply Canvas...
Filters	Artistic	Cartoon...
Filters	Artistic	Clothify...
Filters	Artistic	Cubism...
Filters	Artistic	Glass Tile...
Filters	Artistic	Oilify...
Filters	Artistic	Photocopy...
Filters	Artistic	Softglow...
Filters	Artistic	Waterpixels...
Filters	Artistic	Oil Painting...
Filters	Decor	Add Bevel...
Filters	Decor	Add Border...
Filters	Decor	Coffee Stain...
Filters	Decor	Fuzzy Border...
Filters	Decor	Old Photo...
Filters	Decor	Round Corners...
Filters	Decor	Slide...
Filters	Decor	Stencil Carve...
Windows	Dockable Dialogs
Windows	Hide Docks
Windows	Single-Window Mode
Help	Help
Help	Tip of the Day
Help	About GIMP
Help	Search and Run a Command
""";
}
