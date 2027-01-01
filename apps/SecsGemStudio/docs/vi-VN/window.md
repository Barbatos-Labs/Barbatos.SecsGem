# Cửa sổ Studio

![Cửa sổ Studio: project ở bên trái, mặt bằng và kịch bản ở giữa, chi tiết ở bên phải, trace ở dưới](window.png)

## Cái gì nằm ở đâu?

| Ở đâu | Có gì |
| --- | --- |
| Trên cùng | Mở và lưu, hoàn tác, menu **Xem**, **Chạy**, tốc độ, xem theo khách hàng nào, ngôn ngữ, số phiên bản, và trợ giúp sau nút **?** |
| Bên trái | **Project**: các kịch bản, máy và link. **Các bước**: những gì ghép thành kịch bản. **Bản tin**: đủ 514 bản tin của các tiêu chuẩn |
| Ở giữa, phía trên | Mặt bằng: nhà máy nhìn từ trên xuống, có các bản tin đang chạy |
| Ở giữa, phía dưới | **Kịch bản**: bản vẽ. **Máy**: máy có những gì. **Sản xuất**: nhà máy làm ra gì. **Khách hàng**: mỗi khách khác nhau ở đâu |
| Bên phải | **Chi tiết** của thứ đang chọn, với mọi chỗ sửa được |
| Dưới cùng | **Trace**: những gì đã xảy ra. **Lô hàng**: từng lô đang ở đâu. **Vấn đề**: project đang sai chỗ nào. **AI agent**: ai đang kết nối và đã làm gì |

## Sắp xếp các panel

Mỗi panel có một tên ở phía trên. Nắm tên đó và kéo đi thì panel đi theo, còn các dấu hiện ra trên cửa sổ cho biết
thả vào đâu thì được gì: thả lên một mép là nằm cạnh, thả vào giữa là nằm chung một chỗ với panel đang ở đó. Thả
ra ngoài cửa sổ thì panel có cửa sổ riêng, đặt được sang màn hình thứ hai. Phím tắt ở đó vẫn dùng được như thường.

| Bạn muốn | Làm như sau |
| --- | --- |
| Rộng ra, hẹp lại | Kéo đường kẻ giữa hai panel |
| Cất đi, chỉ để lại tên | Bấm hình ghim. Đưa chuột vào tên ở cạnh cửa sổ thì panel mở ra, bấm hình ghim lần nữa thì nó nằm yên ở đó |
| Đóng | Bấm dấu × của panel |
| Mở lại | Menu **Xem**, có đủ mọi panel. Panel về đúng chỗ cũ |
| Đưa từ cửa sổ riêng về | Bấm hình mũi tên đi xuống khay, hoặc chuột phải vào tên rồi chọn **Đưa về cửa sổ chính** |
| Về như lúc đầu | Menu **Xem**, **Đặt lại bố cục mặc định** |

Menu **Xem** còn có ba bố cục làm sẵn. **Vẽ kịch bản** dành gần hết chỗ cho bản vẽ. **Theo dõi sản xuất** có mặt
bằng thật lớn, trace nằm ngay dưới. **Gỡ lỗi** đặt trace ngay cạnh bản vẽ. Đã có bố cục vừa ý thì chọn **Lưu bố
cục này…** và đặt tên cho nó, từ đó nó nằm trong cùng menu.

![Bố cục Theo dõi sản xuất: mặt bằng lớn, trace ở dưới, các danh sách bên trái chỉ còn tên](layout.png)

Đóng Studio rồi mở lại, mọi panel vẫn ở chỗ bạn đã đặt. Bố cục là của riêng bạn trên máy này chứ không nằm trong
project, nên người khác mở cùng project thì thấy bố cục của họ. Ctrl+K cũng tìm được mọi panel và mọi bố cục.

## Đang chọn cái gì, đang chạy tới đâu?

Chọn một thứ ở nơi này thì nó cũng được chọn ở mọi nơi khác: bản tin trên mặt bằng, dòng của nó trong trace,
và bước đã gửi nó.

| Bạn thấy | Ý nghĩa |
| --- | --- |
| Khung xanh dương quanh một bước, ô trắng trong bản đồ nhỏ | Bước này đang được chọn. Các dây tới nó và đi từ nó đậm hơn |
| Vạch xanh và chữ đậm trong danh sách bên trái | Kịch bản này đang hiện trong bản vẽ. Tên nó cũng nằm trên đầu trang |
| Khung xanh mảnh trong danh sách bên trái | Thứ đang chọn có liên quan tới máy hoặc link này |
| Viền nhạt quanh một thứ | Bấm chuột là chọn đúng thứ này |
| Khung vàng cam quanh một bước, phía trên có giờ | Bước đang chờ. Vòng tròn vơi dần, con số cho biết còn bao lâu, hoặc đã chờ bao lâu nếu không ai biết khi nào xong |
| Khung vàng tươi quanh một bước, phía trên có dòng **đang dừng ở đây** | Lần chạy đang tạm dừng, bước này là bước sắp chạy |
| Chấm đỏ ở góc một bước | Điểm dừng: lần chạy nào cũng tạm dừng ngay trước bước này |
| Thanh vàng ở một máy | Máy đang làm việc, lâu bằng bước chờ nằm sau việc máy vừa làm |
| Hộp nhỏ cạnh một máy hoặc trên máy | Một lô của [dây chuyền](line.md): đang chờ ở đó, hoặc đang được làm |
| Mũi tên chạy dọc một dây | Kịch bản vừa đi qua đường này |
| Khung xanh lá mảnh, khung đỏ | Bước đã xong, bước bị lỗi |

![Một kịch bản đang chạy: HOST chờ event, máy đang làm việc, cả hai bước đều đếm ngược](waiting.png)

Bàn tay mở nghĩa là kéo đi được, bàn tay chỉ nghĩa là bấm được. Dấu cộng hiện ở các cổng, nơi bắt đầu một dây.

## Phím tắt

Bấm phím **?** là hiện tất cả trên một bảng, kèm theo những thao tác bằng chuột.

| Phím | Tác dụng |
| --- | --- |
| Ctrl+K | Tìm hoặc làm bất cứ việc gì: xem bên dưới |
| ? | Mọi phím tắt trên một bảng |
| F1 | Tài liệu này |
| Shift+F10 | Menu của thứ đang chọn |
| Ctrl+Tab, Ctrl+Shift+Tab | Sang kịch bản kế tiếp, về kịch bản trước |
| Ctrl+Z, Ctrl+Y | Hoàn tác, làm lại |
| Ctrl+S, Ctrl+Shift+S | Lưu, lưu sang chỗ khác |
| Ctrl+O, Ctrl+N | Mở project, tạo project mới |

Khi chạy:

| Phím | Tác dụng |
| --- | --- |
| F5 | Chạy kịch bản đang hiện hoặc cả dây chuyền, tùy theo lựa chọn cạnh nút **Chạy** |
| F6 | Dừng đồng hồ, rồi cho chạy tiếp |
| F10 | Một bước |
| Ctrl+F10 | Chạy tới bước đang chọn |
| F9 | Đặt điểm dừng ở các bước đang chọn, hoặc gỡ ra |
| Shift+F5 | Kết thúc lần chạy |

Trong bản vẽ:

| Phím | Tác dụng |
| --- | --- |
| Space | Tìm một bước để thêm vào, theo tên hoặc theo bản tin |
| Ctrl+F | Tìm thứ đã có trong bản vẽ. Đang ở một danh sách thì tới ô tìm của danh sách đó |
| F3, Shift+F3 | Chỗ tìm thấy kế tiếp, và chỗ trước |
| Ctrl+← ↑ ↓ → | Chọn bước nằm bên cạnh bước đang chọn |
| ← ↑ ↓ → | Dời thứ đang chọn. Giữ Shift thì dời xa gấp năm lần |
| N | Đặt ghi chú ngay chỗ con trỏ |
| F2 | Viết lên ghi chú đang chọn, đổi tiêu đề khung đang chọn, hoặc đổi tên dòng đang chọn |
| F | Hiện cả kịch bản |
| Ctrl+D | Nhân bản thứ đang chọn: các bước, ghi chú, khung, hoặc một dòng trong danh sách bên trái |
| Ctrl+A, Ctrl+C, Ctrl+V | Chọn hết, chép và dán |
| Ctrl+G, Ctrl+Shift+G | Tạo khung quanh các bước đang chọn, bỏ khung |
| Delete | Xóa thứ đang chọn: các bước, ghi chú, một dây, hoặc một dòng trong danh sách bên trái |

Trên mặt bằng:

| Phím | Tác dụng |
| --- | --- |
| Home | Hiện cả mặt bằng |
| F | Tới thứ đang chọn |
| ← ↑ ↓ → | Di chuyển mặt bằng |
| +, − | Phóng to, thu nhỏ |

## Tìm hoặc làm bất cứ việc gì

Ctrl+K, hoặc nút **Tìm…** ở trên cùng, mở một ô duy nhất cho mọi thứ. Gõ một hai chữ rồi bấm Enter:

- tên một bước, ghi chú, khung, máy hoặc kịch bản thì Studio đưa bạn tới đó;
- tên hoặc số của một event, alarm, lệnh hay biến, ví dụ 102, thì trang **Máy** mở ra đúng dòng của nó;
- một bản tin, ví dụ S6F11, thì trang **Bản tin** mở ra ở đó;
- tên một sản phẩm hoặc số lô thì trang của nó mở ra ở đó;
- tên một loại bước thì một bước mới được đặt ngay sau bước đang chọn;
- một việc cần làm, ví dụ **Gỡ mọi điểm dừng**. Việc nào có phím tắt thì phím đó ghi sẵn bên cạnh.

Gõ nhiều chữ để thu hẹp lại, theo thứ tự nào cũng được: *102 event*. Không cần gõ dấu tiếng Việt. Khi chưa gõ gì,
danh sách bắt đầu bằng những việc bạn vừa làm gần đây.

Ctrl+F chỉ tìm trong bản vẽ, và tìm cả trong nội dung của các bước: một giá trị, một CEID, tên một máy. F3 đi tiếp tới
chỗ kế tiếp mà không cần mở danh sách.

## Chuột phải

Bấm chuột phải vào thứ gì thì hiện menu những việc làm được với thứ đó. Nó cũng được chọn luôn, để bạn thấy menu
đang nói về cái gì. Việc nào có phím tắt thì menu ghi sẵn bên cạnh. Shift+F10 mở menu mà không cần chuột.

| Bấm vào | Menu có, ví dụ |
| --- | --- |
| Một bước | **Thêm bước phía sau…**, **Chạy tới đây**, **Điểm dừng**, **Bỏ qua khi chạy**, **Chọn mọi bước phía sau**, **Xóa và nối liền lại** |
| Nhiều bước đang chọn | **Căn chỉnh**, **Đóng khung lại** |
| Một dây | **Chèn một bước vào giữa…** |
| Chỗ trống trong bản vẽ | **Thêm bước…**, **Đặt ghi chú ở đây**, **Dán vào đây** |
| Một kịch bản | **Đổi tên**, **Nhân bản** |
| Một máy, trong danh sách hoặc trên mặt bằng | **Tới chỗ của nó trên mặt bằng**, **Đổi tên**, **Nhân bản** |
| Chỗ trống trên mặt bằng | **Thêm máy ở đây** |
| Một lô, trong panel hoặc trên mặt bằng | **Cho đi tiếp**, **Xem trong trace**, **Theo dõi lô này**, **Sao chép số lô** |
| Một dòng trong trace | **Lưu vào project**, **Tra trong danh sách bản tin**, và **Sao chép**, dạng SML hoặc JSON |
| Một bản tin, hoặc một dòng ở trang **Máy** | **Đưa vào kịch bản** |

Máy nhân bản ra có link riêng tới cùng HOST. Khách hàng nào có điểm khác ở bản gốc thì ở bản sao cũng khác như
vậy.

## Làm bằng tay trong lúc chạy

Bạn can thiệp được vào một lần chạy. Bấm chuột phải vào một máy để **Phát event**, **Bật hoặc tắt alarm**,
**Gửi lệnh** hoặc **Gây lỗi**. Một bước thì có **Làm ngay bước này**, còn các dòng ở trang **Máy** có
**Phát ngay**, **Bật ngay** và **Gửi ngay**.

Việc đó xảy ra ngay lập tức, song song với kịch bản, và dùng giá trị các biến đang có lúc ấy. Trace ghi rõ đó là
việc làm bằng tay. Nếu không làm được thì lần chạy vẫn tiếp tục, và Studio cho biết vì sao.

Máy nằm ngoài Studio hoặc không tham gia lần chạy thì không làm gì được. Event vừa thêm trong lúc đang chạy thì
từ lần chạy sau mới có.

## Tạm dừng trước một bước

Muốn xem kỹ một chỗ bao lâu tùy ý thì cho lần chạy tạm dừng ngay ở đó.

- **Chạy tới đây**, trong menu của một bước hoặc bằng Ctrl+F10, dừng đúng một lần. Đang chạy thì chạy tiếp cho tới khi
  sắp đến bước này, còn chưa chạy thì bắt đầu chạy.
- **Điểm dừng**, cũng trong menu đó hoặc bằng F9, có tác dụng với mọi lần chạy và mọi lượt đi qua, kể cả trong vòng lặp.
  Bấm vào chấm đỏ là gỡ ra.

Bản vẽ tự đưa bạn tới bước đó, dù nó nằm ở kịch bản nào, và đồng hồ đứng lại: không timer nào hết giờ trong lúc bạn
xem. F10 chạy bước này rồi dừng trước bước kế tiếp, còn F6 cho chạy tiếp.

Điểm dừng là của riêng bạn chứ không phải của project. Nó không được lưu, và mở project khác thì không còn nữa. Bước chỉ
cung cấp giá trị cho bước khác thì không có điểm dừng, vì không lần chạy nào đi qua nó. Với máy thật thì chỉ có kịch bản
đứng lại, còn các timer ở đầu bên kia vẫn chạy.

## Mặt bằng

Lăn chuột để phóng to, thu nhỏ. Kéo chuột giữa để di chuyển, kéo chuột phải để nghiêng. Bấm đúp vào một máy để
tới gần nó. Kéo một máy để đặt sang chỗ khác.

Đèn của máy cho biết máy đang thế nào, bằng cả màu lẫn hình:

| Đèn | Ý nghĩa |
| --- | --- |
| xám | chưa kết nối |
| vàng | đã nối, chưa giao tiếp |
| trắng | off-line |
| xanh dương | on-line, người đứng máy đang điều khiển |
| xanh lá | on-line, HOST đang điều khiển |
| đỏ | đang có alarm |

Những gì bạn thấy là một lần chiếu lại: bản tin nào cũng chạy đủ chậm để nhìn kịp, dù thật ra nhanh tới đâu.
Nút có hình mũi tên chiếu lại cả lần chạy, từng bản tin một. **Bám theo bản tin** giữ cho bản tin đang chạy
luôn trong tầm nhìn.

## Trace

- **Điều khiển HSMS** ẩn hoặc hiện những bản tin chỉ dùng để giữ link, như Select và Linktest.
- **Các bước** cho thấy thêm mỗi bước bắt đầu và kết thúc lúc nào.
- **Cuộn theo** luôn hiện dòng mới nhất.
- Khi dây chuyền chạy, cột **Lô** cho biết dòng đó nói về lô nào. **Hiện lại mọi lô** để thôi chỉ xem một lô.
- **Tìm** giúp tìm một máy, một bản tin hoặc một chữ.
- Bấm vào tên một cột để sắp xếp theo cột đó, bấm lần nữa để đảo ngược. Mũi tên cho biết đang xếp theo cột
  nào. Bấm **Thời gian** thêm một lần thì dòng mới nhất nằm trên cùng.
- Bấm chuột phải vào **Thời gian** còn chọn được cách hiện giờ: giờ thật tới phần nghìn giây, giờ thật gọn tới
  giây, hoặc tính từ lúc bắt đầu chạy. Studio nhớ lựa chọn này. Ngày tháng nằm trong chú thích của ô giờ.
- Bấm chuột phải vào một dòng để chỉ xem bản tin đó hoặc máy đó. **Hiện lại mọi dòng** để xem đủ như cũ.

Lần chạy bắt đầu đúng giờ thật, rồi từ đó có đồng hồ riêng. Với tốc độ 20×, một phút trôi qua trong ba giây, và
các timer của giao thức cũng nhanh theo như vậy. Khi đồng hồ này lệch với giờ thật, vì tốc độ hoặc vì tạm dừng,
dòng trên cùng có thêm chữ **giờ mô phỏng**.

## Lưu và mở

Một project là một thư mục: mỗi máy, mỗi kịch bản, mỗi khách hàng là một tệp riêng. Đưa vào Git thì ai cũng
thấy ai đã sửa gì. Nếu có người đã sửa một tệp sau khi bạn mở project, Studio cho biết là tệp nào trước khi
ghi đè lên.

Muốn mở nhanh, kéo thư mục của project hoặc một gói từ Explorer thả vào cửa sổ.
