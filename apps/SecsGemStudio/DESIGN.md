# SecsGemStudio: tài liệu thiết kế kỹ thuật

Bản 3, 31/12/2026. Trạng thái: **đã làm xong từ Giai đoạn 0 đến Giai đoạn 7, trừ số đo 60 FPS trên máy văn
phòng.** Kết quả ở các mục 5.4 đến 5.11.

Tài liệu dựa trên mã nguồn hiện tại của `Barbatos.SecsGem` 0.1.0, `Barbatos.Wpf` 2.6.0 và `Barbatos.i18n`
2.0.0. Những gì chưa kiểm chứng được ghi rõ ở mục 1.4.

---

## 1. Mục tiêu và phạm vi

### 1.1 Mục tiêu

1. Nhìn thấy cuộc hội thoại MES/HOST – Equipment: ai gửi gì, cho ai, lúc nào, vì sao.
2. Mô tả nghiệp vụ riêng của từng khách hàng bằng graph, không phải bằng code điều khiển rải rác.
3. Chạy đúng giao thức thật: mọi bản tin đi qua `Barbatos.SecsGem`, có Select, Linktest, T3–T8 và stream 9,
   không phải hoạt cảnh dựng sẵn.
4. AI agent làm được mọi việc người dùng làm trên graph, qua cùng một đường lệnh, và người dùng hoàn tác được.

### 1.2 Phạm vi phiên bản 1

| Trong V1 | Ngoài V1 |
| --- | --- |
| GEM (E30) trên HSMS-SS (E37) | SECS-I qua RS-232 |
| Đóng vai HOST, Equipment hoặc cả hai | GEM300 (E87, E90, E40, E94) dạng node chuyên dụng |
| Link trong bộ nhớ và link TCP ra thiết bị ngoài | Nhiều người cùng sửa một project |
| Tiếng Việt và tiếng Anh | Mô hình CAD, chuyển động robot, va chạm |

GEM300 đã có package sẵn trong `Barbatos.SecsGem`. Kiến trúc chừa chỗ để thêm node cho chúng sau; trong V1 vẫn
gửi được các bản tin này bằng node bản tin thô.

### 1.3 Sáu dữ kiện từ mã nguồn đã định hình thiết kế

| # | Dữ kiện | Hệ quả |
| --- | --- | --- |
| 1 | `Barbatos.Wpf.Core` chỉ có **MCP client** (`ConfigureMcp`, `IMcpServerRegistry`, `IAiAgentFactory`), không có MCP server | Studio phải tự dựng lớp server. SDK `ModelContextProtocol.Core` 2.4.1 mà Wpf.Core kéo theo đã có sẵn `McpServer` và `StreamServerTransport`, nên không cần thêm SDK khác hay ASP.NET |
| 2 | `AddSecsGem` đăng ký đúng **một** `HsmsConnection` cho mỗi container | Mỗi phiên HSMS chạy trong một container DI con riêng |
| 3 | `WpfApp` không chạy `IHostedService` | `RunAsHostedService()` không có tác dụng trong Studio. Engine tự gọi `HsmsConnection.RunAsync` và `GemEquipment.RunAsync` |
| 4 | `InMemorySecsTransport` dùng lại một cặp pipe cố định cho mọi lần kết nối | Không diễn tả được "rút cáp". Studio viết transport riêng qua interface công khai `ISecsTransport` |
| 5 | `HsmsConnection` không có sự kiện "đã gửi/nhận frame" | Trace nghe ngay tại transport, không cần sửa thư viện |
| 6 | `Barbatos.i18n` 2.0 chỉ có `net10.0` và `net11.0`; `Barbatos.SecsGem` có `net8.0` đến `net10.0` | Studio dùng `net10.0`; phần WPF dùng `net10.0-windows10.0.17763.0`, là dạng Wpf.Core bắt buộc |

Ngoài ra, **`Barbatos.SecsGem` chưa có trên NuGet.org**; `Barbatos.Wpf.*` và `Barbatos.i18n.*` thì đã có.
Studio tham chiếu thẳng vào project trong repo nên không phải chờ phát hành (Q1 và Q3, mục 6).

### 1.4 Điều chưa kiểm chứng

- **60 FPS trên máy văn phòng.** Máy build Windows không có card đồ họa, chỉ đạt 45–52 FPS với cảnh 3D. Luồng
  UI thì đã đạt mục tiêu.
- Panel AI trong app, link TCP ra thiết bị ngoài và hồ sơ khách hàng: chưa thử, thuộc các giai đoạn sau.
- Phần WPF chỉ chạy được trên Windows. Phần engine và MCP đã chạy trên cả Linux lẫn Windows.

---

## 2. Kiến trúc và cấu trúc project

### 2.1 Các tầng

```
                      SecsGemStudio.App   (composition root, WPF exe)
                               |
      +------------------------+-------------------------+
      |                        |                         |
 Presentation.TopDown    Presentation.Graph          Mcp  <---- Mcp.Bridge (exe)
      |                        |                         |
 Presentation.Abstractions ----+                  Mcp.Abstractions
      |                                                  |
      +-----------------> Application.Abstractions <-----+
                               ^            ^
                               |            |
                          Application    Persistence
                               |
                               v
                       Simulation.Abstractions
                          ^            ^
                          |            |
                     Simulation     SecsGem  ----> Barbatos.SecsGem.*

      Mọi project phía trên đều nhìn thấy Domain. Domain không nhìn thấy ai.
```

Mũi tên là chiều phụ thuộc. Ba tầng giao thức, graph và MCP không tham chiếu nhau; chúng chỉ gặp nhau qua
`.Abstractions` và ở `App`.

### 2.2 Danh sách project

Tên đầy đủ có tiền tố `Barbatos.SecsGemStudio.`. Mã nguồn nằm trong `apps/SecsGemStudio` của repo
`Barbatos.SecsGem`, và có mặt trong solution chính ở thư mục `apps`. Studio còn có một solution riêng cho ai chỉ cần
Studio, và một workflow riêng cho những việc chỉ ứng dụng mới cần. Các package SECS/GEM được tham chiếu bằng `ProjectReference`.
Không project nào dưới `apps/` bị đóng gói, và không project nào dưới `src/` được tham chiếu ngược lại.

| Project | Nội dung | Phụ thuộc ngoài | TFM |
| --- | --- | --- | --- |
| `Domain` | Project, endpoint, link, graph, danh mục node, bộ kiểm tra hợp lệ, hồ sơ khách hàng | không | `net10.0` |
| `Application.Abstractions` | Các lệnh sửa, `IProjectSession`, `IProjectCommandBus`, `IProjectStore`, `IMessageCatalog`, `ITraceReader` | không | `net10.0` |
| `Application` | Áp lệnh sửa, undo/redo, áp hồ sơ khách hàng, điều phối lần chạy | `DependencyInjection.Abstractions`, `Logging.Abstractions` | `net10.0` |
| `Simulation.Abstractions` | `ISimulationEngine`, `IEndpointRuntime`, `INodeExecutor`, `ITraceSink`, `TraceEvent` | không | `net10.0` |
| `Simulation` | Trình chạy graph, đồng hồ mô phỏng, bộ lập lịch | không | `net10.0` |
| `SecsGem` | Bộ chuyển đổi sang `Barbatos.SecsGem`: endpoint, cáp ảo, trace, node executor SECS/GEM | `Barbatos.SecsGem`, `.Gem`, `.Catalog`, `.Serialization.Json` | `net10.0` |
| `Persistence` | Đọc/ghi thư mục project, nâng cấp schema, xuất gói khách hàng | `DependencyInjection.Abstractions` | `net10.0` |
| `Codes` | Vẽ và đọc QR, Data Matrix; node quét mã | `ZXing.Net` (Q8) | `net10.0` |
| `Mcp.Abstractions` | Quyền của agent, trạng thái và nhật ký của agent | không | `net10.0` |
| `Mcp` | MCP server, tool, skill, named pipe | `ModelContextProtocol.Extensions.Skills` 2.4.1, `DependencyInjection.Abstractions`, `Logging.Abstractions` | `net10.0` |
| `Mcp.Bridge` | Exe nhỏ nối stdio với named pipe; có chế độ không giao diện | không | `net10.0` |
| `Presentation.Abstractions` | Lựa chọn dùng chung, chữ, luồng của cửa sổ, hợp đồng hộp thoại và cài đặt | không | `net10.0` |
| `Presentation` | Mọi thứ trên màn hình mà không cần màn hình: view model, tệp ngôn ngữ, kịch bản mẫu | `CommunityToolkit.Mvvm`, `Barbatos.i18n.DependencyInjection`, `.Json`, `Markdig` | `net10.0` |
| `Presentation.TopDown` | `Viewport3D`, camera, cảnh, hoạt cảnh gói tin | `Barbatos.Wpf.Aquarius`, `Barbatos.i18n.Wpf` | `net10.0-windows…` |
| `Presentation.Graph` | Canvas của graph, danh sách bước, inspector, và bộ màu chung | như trên, `Nodify` (Q2) | `net10.0-windows…` |
| `Presentation.Docking` | Các panel: xếp cạnh nhau, thu vào cạnh, tách ra cửa sổ riêng | `Dirkster.AvalonDock`, `Barbatos.i18n.Wpf` | `net10.0-windows…` |
| `Updates` | Danh sách phiên bản trên GitHub, tải bộ cài và so mã. Project duy nhất hỏi ra bên ngoài | `DependencyInjection.Abstractions` | `net10.0` |
| `App` | Cửa sổ, bảng trace, bảng bản tin, bảng của máy, hộp thoại, cài đặt, panel AI | `Barbatos.Wpf.Core` | `net10.0-windows…` |

Đến hết Giai đoạn 2 đã có bảy project: bốn project của Giai đoạn 1 (`Domain`, `Application.Abstractions`,
`Application`, `Persistence`), thêm `Simulation.Abstractions`, `Simulation` và `SecsGem`. Các kiểu của giai
đoạn sau (`IMessageCatalog`, hồ sơ khách hàng) được thêm khi giai đoạn đó cần. Engine không biết SECS/GEM:
`SecsGem` đưa node của mình vào qua `INodeKit`, và `Simulation` có bộ node điều khiển luồng của riêng nó.

Giai đoạn 3 thêm bốn project nữa. `Presentation` không có trong bản thiết kế đầu: view model được tách khỏi WPF
để
test chạy được cả trên Linux. Hai project WPF chỉ còn XAML và phần mà chỉ WPF mới biết, như kéo thả và phím bấm.

Hai project `Application` dùng namespace `Barbatos.SecsGemStudio.Editing`. Một namespace tên `Application` nằm
cạnh các cửa sổ sẽ che mất lớp `Application` của WPF.

`Catalog` là "phụ thuộc của test, không phải của thư viện" theo quy tắc của repo này. Studio là ứng dụng nên
dùng được, như `Samples.Host` đang dùng.

### 2.3 DI: một container gốc, nhiều container con

```
WpfApp.Services (container gốc)
  |- IProjectSession, IProjectCommandBus, ISimulationEngine, IMcpEndpointHost ...
  |
  '- khi bấm Run, với mỗi phiên HSMS engine tạo một container con:
       MES-1 : ETCH-01  -> HsmsConnection (Active)  + GemHost
       MES-1 : CVD-02   -> HsmsConnection (Active)  + GemHost
       ETCH-01          -> HsmsConnection (Passive) + GemEquipment
       CVD-02           -> HsmsConnection (Passive) + GemEquipment
```

- HSMS-SS chỉ cho một phiên selected trên một kết nối, nên MES nối N máy có N phiên. Người dùng vẫn thấy một
  khối MES.
- Mọi container con nhận chung một `TimeProvider` là đồng hồ mô phỏng.
- `GemEquipmentModel` dựng một lần lúc khởi động. Đổi SVID, CEID hay lệnh từ xa chỉ có hiệu lực ở lần chạy
  sau; UI báo rõ điều này.

### 2.4 Mô hình dữ liệu project

| Thực thể | Trường chính | Ghi chú |
| --- | --- | --- |
| `SimulationProject` | `Id`, `Name`, danh sách endpoint, link, kịch bản, bản tin | Bất biến: mỗi lần sửa tạo ra một bản mới, phần không đổi dùng chung |
| `Endpoint` | `Id`, `Role` (Host, Equipment), `Drive` (Simulated, External), `Archetype`, `Position`, `Rotation` | `External` là hệ thống thật bên ngoài |
| `EquipmentDefinition` | Status/data variable, constant, collection event, alarm, remote command, report mặc định | Ánh xạ thẳng sang `GemEquipmentModelBuilder` |
| `Link` | Host, Equipment, `DeviceId`, vai Active/Passive, transport (InMemory, Tcp), T3–T8, Linktest, `FaultProfile` | Ánh xạ sang `SecsGemOptions` |
| `Product` | Mẫu số lô, mẫu mã sản phẩm, số sản phẩm mỗi lô, tỉ phần, `Route` | Mỗi `Operation` của lộ trình có các máy, kịch bản, recipe, thời gian, tỉ lệ hỏng, vật tư |
| `ProductionPlan` | Khoảng cách giữa hai lô, số lô nhiều nhất, tổng số, lô gấp, số gieo | Không có tổng số thì dây chuyền chạy mãi |
| `Scenario` | `Nodes`, `Edges`, `Groups`, `Notes`, `Variables` | `Variables` là "blackboard" như Shader Graph. `Notes` không tham gia khi chạy |
| `Node` | `Id`, `Type`, `TypeVersion`, `EndpointRef`, `Parameters`, `CanvasPosition` | `TypeVersion` để nâng cấp node cũ |
| `Edge` | Cổng nguồn, cổng đích | Kiểu cổng kiểm tra lúc nối |
| `CustomerProfile` | Danh sách ghi đè trên project gốc | Xem mục 3.7 |
| `MessageTemplate` | Tên và nội dung SML | Lưu tệp `.sml` riêng, dễ đọc và so sánh |

`Revision` thuộc về **phiên làm việc**, không thuộc về project và không được lưu ra tệp. Nó chỉ tăng, kể cả
khi hoàn tác hay mở project khác, nên AI gửi kèm một số cũ thì luôn bị phát hiện. Nếu lưu vào `project.json`,
mỗi
lần kéo một node sẽ sửa tệp đó và hai người cùng làm sẽ luôn xung đột git. `SchemaVersion` thì ngược lại: chỉ
có trong tệp.

Lưu dưới dạng **thư mục** để so sánh bằng git được, và để AI sửa một kịch bản không đụng tệp khác:

```
Fab12-Demo.sgs/
  project.json            tên, schema, danh sách endpoint và link
  equipment/etch-01.json  định nghĩa GEM của từng máy
  scenarios/lot-start.json
  products/sensor.json    sản phẩm và lộ trình; kế hoạch nằm trong project.json
  customers/customer-a.json
  messages/s2f41-start.sml
  layout.json             vị trí 3D, vị trí node, camera
  traces/                 kết quả chạy, không đưa vào git
```

Quy tắc lưu:

- Chỉ ghi tệp có nội dung thật sự đổi. Khác kiểu xuống dòng không tính là đổi, và tệp mà ai đó trình bày lại
  bằng tay thì giữ nguyên cách trình bày.
- Tệp bị người khác sửa sau khi mở thì **không ghi đè**: báo tên tệp và chỉ ghi khi người dùng đồng ý.
- Tên trường lạ trong JSON bị từ chối, kèm tên tệp và số dòng. Nếu bỏ qua thì lần lưu sau sẽ làm mất nó.
- Tham chiếu tới thứ không còn (thường do merge) vẫn mở được, và bộ kiểm tra chỉ ra chỗ cần sửa.

"Xuất cho khách hàng" tạo một tệp `.sgspkg` (zip) đã áp hồ sơ khách hàng, không chứa trace và không chứa hồ sơ
của khách khác.

### 2.5 Một đường lệnh duy nhất

Mọi thay đổi, dù từ chuột, bàn phím hay AI, đều là một lệnh qua `IProjectCommandBus`:

```
GUI graph --+
GUI 3D -----+--> lệnh sửa --> kiểm tra --> áp vào Domain --> Revision + 1 --> ProjectChanged
MCP tool ---+                    |                                                 |
                                 '--> lỗi có mã, không áp gì          3D, Graph, MCP cùng cập nhật
```

Nhờ vậy undo/redo, kiểm tra hợp lệ và đồng bộ ba khung nhìn chỉ viết một lần. Một loạt sửa của AI là **một**
bước undo.

- Một loạt sửa được áp hết hoặc không áp gì. `dryRun` cho biết kết quả mà không đổi project.
- Chỉ **từ chối** những gì để lại một project trỏ vào chỗ trống, ví dụ nối link tới máy không có. Những gì
  chưa chạy được, ví dụ một máy có hai link, là việc của bộ kiểm tra: người đang làm dở phải đi qua được.
- Cổng đã có dây thì từ chối. Muốn thay dây, giao diện gửi "gỡ" và "nối" trong cùng một loạt.
- Giữ 500 bước undo.

---

## 3. Mô hình mô phỏng: top-down 3D và graph

### 3.1 Bố cục màn hình

```
+----------------------------------------------------------------------------+
| Project | Khách hàng [Customer A v] | Run  Pause  Step | 1x | Máy thật | vi |
+-----------+----------------------------------------------+-----------------+
| Endpoint  |  Top-Down 3D (Viewport3D)                    | Inspector       |
| Kịch bản  |                                              | (đối tượng      |
| Bảng node +----------------------------------------------+  đang chọn)     |
| Bản tin   |  Graph Editor                                | Panel AI        |
+-----------+----------------------------------------------+-----------------+
| Trace: thời gian | link | chiều | SxFy | tên | node | SML                  |
+----------------------------------------------------------------------------+
```

Đây là bố cục mặc định. Từ Giai đoạn 10, người dùng dời được mọi panel (mục 5.15).

Chọn ở đâu cũng sáng ở mọi nơi: bấm một dòng trace thì link trên 3D và node đã gửi bản tin cùng sáng.

### 3.2 Cảnh 3D

| Đối tượng | Hình học | Mã hóa thông tin |
| --- | --- | --- |
| MES/HOST | Khối thấp, rộng, 1 mesh | Màu viền: trạng thái chung các phiên |
| Equipment | 5–6 mẫu khối (etch, CVD, litho, metrology, stocker, generic), mỗi mẫu tối đa 300 tam giác | Đèn tháp theo trạng thái (bảng dưới) |
| Link | Dải phẳng nằm trên sàn, gấp khúc vuông góc | Xám: chưa nối; vàng: Connected; xanh: Selected; đỏ đứt: lỗi |
| Gói tin | Khối nhỏ chạy trên dải | Màu theo nhóm: kết nối, điều khiển, sự kiện, cảnh báo, dữ liệu, lỗi S9 |
| Nhãn chữ | Lớp `Canvas` 2D phủ lên, chiếu từ tọa độ 3D | Tên máy, `S2F41 START` |

| Trạng thái máy | Nguồn trong thư viện | Đèn |
| --- | --- | --- |
| Chưa có link | `HsmsConnectionState.NotConnected` | Tắt |
| Có link, chưa giao tiếp GEM | `GemEquipment.IsCommunicating = false` | Vàng |
| Offline | `GemControlState` nhóm offline | Trắng |
| Online Local | `GemControlState.OnlineLocal` | Xanh dương |
| Online Remote | `GemControlState.OnlineRemote` | Xanh lá |
| Đang có alarm | `GemEquipment.IsAlarmSet` | Đỏ, đè lên màu khác |

Trạng thái luôn có cả màu, biểu tượng và chữ, để người mù màu vẫn đọc được.

### 3.3 Camera

Một `PerspectiveCamera`, mặc định nghiêng 70° so với sàn, khóa trong khoảng 45°–89°. Không cho đúng 90° vì khi
đó `LookDirection` song song `UpDirection` và camera lật ngẫu nhiên.

| Thao tác | Cách làm |
| --- | --- |
| Pan | Kéo chuột giữa hoặc Space + kéo |
| Zoom | Lăn chuột, giữ điểm dưới con trỏ đứng yên |
| Focus | Phím `F` hoặc bấm đúp: đưa đối tượng vào khung trong 250 ms |
| Toàn cảnh | Phím `Home` |
| Theo dõi | Bật "Follow": camera bám link đang có bản tin |

| Đại lượng | Quy tắc nhanh (FOV 45°, màn 16:9) | Công thức đầy đủ |
| --- | --- | --- |
| Khoảng cách để thấy vùng rộng `W`, sâu `H` | `d ≈ max(1,3·W ; 2,4·H)` | `d = 1,1 · max( W/2 / tan(fov/2) ; (H/2)·a / tan(fov/2) )`, `a` là tỉ lệ rộng/cao; `FieldOfView` của WPF là góc **ngang** |
| Pan: mét trên một pixel | `≈ 0,83·d / bề rộng khung (px)` | `2·d·tan(fov/2) / bề rộng khung (px)` |
| Zoom mỗi nấc | gần hơn 10% | `d ← d · 0,9ⁿ`, kẹp trong `[d_min ; d_max]` |

### 3.4 Ngân sách hiệu năng

Mục tiêu đề xuất: **50 thiết bị, 50 link, 128 gói tin cùng lúc, 60 FPS trên máy có `RenderCapability.Tier`
2**, luồng UI không quá 8 ms mỗi khung.

| Quy tắc | Lý do, theo tài liệu hiệu năng WPF 3D của Microsoft |
| --- | --- |
| `Viewport3D.ClipToBounds = false` | Mặc định đang bật và có thể rất chậm |
| `Viewport3D.IsHitTestVisible = false`; tự tìm đối tượng bằng tia cắt hộp bao của từng máy (cắt mặt sàn thì chọn lệch, vì máy có chiều cao) | Hit test 3D chạy bằng phần mềm |
| Chỉ một `Viewport3D`; bản đồ nhỏ vẽ 2D | Khuyến nghị giảm số `Viewport3D` |
| Mesh, material, brush dùng chung và `Freeze()` | Giảm bộ nhớ và tăng tốc |
| Đổi trạng thái bằng cách thay tham chiếu material đã đóng băng, không animate màu | Suy ra từ quy tắc trên |
| Chỉ `SolidColorBrush` + `DiffuseMaterial`; không `VisualBrush`, `BitmapEffect` | Brush đơn sắc nhanh nhất; `BitmapEffect` tắt tăng tốc phần cứng |
| 1 `AmbientLight` + 1 `DirectionalLight`, không đổi lúc chạy | Hai loại đèn rẻ nhất; đổi số đèn có thể phải biên dịch lại shader |
| Sàn và link gộp mesh, mỗi mesh dưới 20.001 đỉnh và 60.003 chỉ số | Đúng giới hạn được khuyến nghị |
| Gói tin lấy từ pool 128 đối tượng, chỉ đổi transform | Animate từng đỉnh kém hiệu quả |
| Chỉ bám `CompositionTarget.Rendering` khi có gì đang chuyển động | Đứng yên thì không tốn CPU |

Máy có Tier thấp hơn 2: tắt khử răng cưa, pool còn 32, bỏ hiệu ứng bám camera.

### 3.5 Hoạt cảnh là phát lại, không phải engine

Một cặp request/reply trong bộ nhớ xong nhanh hơn mắt nhìn được nhiều. Vì vậy khung nhìn 3D **phát lại trace**
theo nhịp riêng, khoảng 600 ms cho một gói tin, và không bao giờ bắt engine chờ.

- Trên mỗi link, gói tin xếp hàng theo số thứ tự trace, nên reply luôn chạy sau request.
- Hàng đợi quá dài thì gộp thành một khối ghi "×37".
- Lưu trace xong mở lại vẫn xem được y như lúc chạy, kể cả khi không có engine.

### 3.6 Graph Editor

Giống Shader Graph ở giao diện: cổng có kiểu và màu, blackboard, sub-graph, nhóm node, tìm node bằng phím
Space, xem trước SML ngay trên node.

Khác ở ngữ nghĩa: Shader Graph chỉ có luồng dữ liệu, còn nghiệp vụ SECS/GEM có **thứ tự thời gian**. Nên graph
có thêm cổng luồng chạy, gần với Unity Visual Scripting hơn.

| Loại cổng | Màu | Nội dung |
| --- | --- | --- |
| Flow | Trắng | Thứ tự thực hiện |
| Endpoint | Tím | HOST hoặc máy nào |
| Message | Cam | Một bản tin SxFy |
| Item | Vàng | Một item SECS-II |
| Value | Xanh | Chữ, số, đúng/sai |

**Bộ node V1**

| Nhóm | Node | Bản tin | API đã có |
| --- | --- | --- | --- |
| Kết nối | Connect, Linktest, Deselect | Select, Linktest, Deselect | `HsmsConnection.RunAsync`, `LinkTestAsync`, `DeselectAsync` |
| | Disconnect | Đóng link, hoặc Separate.req | Dừng `RunAsync`. Thư viện chỉ nhận chứ chưa gửi Separate.req, nên lớp transport của Studio tự chèn frame này |
| Giao tiếp | Establish Communications | S1F13/F14 | `GemHost.EstablishCommunicationsAsync` |
| | Are You There | S1F1/F2 | `GemHost.AreYouThereAsync` |
| | Request Online, Request Offline | S1F17/F18, S1F15/F16 | `RequestOnlineAsync`, `RequestOfflineAsync` |
| Lệnh từ xa | Send Remote Command | S2F41/F42 | `GemHost.SendHostCommandAsync` |
| | On Remote Command (phía máy) | S2F41 | `GemEquipmentModelBuilder.AddRemoteCommand` |
| Event Report | Define, Link, Enable Report | S2F33, S2F35, S2F37 | `DefineReportsAsync`, `LinkEventsAsync`, `EnableEventsAsync` |
| | Trigger Event (phía máy) | S6F11/F12 | `GemEquipment.TriggerEventAsync` |
| | On Event Report (phía HOST) | S6F11 | `GemHost.EventReportReceived` |
| Alarm | Enable Alarm | S5F3/F4 | `EnableAlarmAsync` |
| | Set, Clear Alarm | S5F1/F2 | `SetAlarmAsync`, `ClearAlarmAsync` |
| | On Alarm | S5F1 | `GemHost.AlarmReceived` |
| Thu thập dữ liệu | Read Status, Read Constants | S1F3/F4, S2F13/F14 | `ReadStatusAsync`, `ReadConstantsAsync` |
| | Start Trace, On Trace Data | S2F23, S6F1 | `StartTraceAsync`, `TraceDataReceived` |
| Bản tin thô | Send Message, On Message, Reply | Bất kỳ | `SendAsync`, `PostAsync`, handler trong router |
| Điều khiển luồng | Start, Delay, Wait For, Branch, Switch, Loop, Fork, Join, Sub-graph, Set Variable | – | Engine |
| Kiểm chứng | Assert, Expect Message, Log | – | Engine |
| Gây lỗi | No Reply, Delay Reply, Cut Cable, Corrupt Body, Stall Mid-Frame | T3, T8, S9F7 | Cáp ảo và router bọc |

Bảng bản tin ở cột trái lấy từ `Barbatos.SecsGem.Catalog` (514 bản tin, 388 data item), nên node Send Message
biết sẵn cấu trúc và cảnh báo khi nội dung lệch bằng `FindMismatch`.

**Kiểm tra hợp lệ khi đang vẽ.** Vài ví dụ; danh sách đủ nằm trong `IssueKinds.cs`. `SGS2002` và `SGS3001` có
từ Giai đoạn 2, cùng nhóm `SGS3…` nói vì sao một lần chạy không bắt đầu được hoặc bị hỏng:

| Mã | Mức | Điều kiện |
| --- | --- | --- |
| `SGS1001` | Lỗi | Một Equipment nối hơn một link (HSMS-SS) |
| `SGS1002` | Cảnh báo | `DeviceId` hai đầu khác nhau, sẽ sinh S9F1 |
| `SGS1003` | Lỗi | Hai đầu cùng Active hoặc cùng Passive |
| `SGS2001` | Lỗi | CEID, VID hoặc ALID không có trong định nghĩa máy |
| `SGS2002` | Cảnh báo | Nội dung bản tin lệch với catalogue |
| `SGS2003` | Cảnh báo | Node Wait For không nối cổng Timeout |
| `SGS2015` | Lỗi | Bước này do một bên ở ngoài Studio làm |
| `SGS3001` | Lỗi | Tốc độ khác 1x khi có link TCP |

**Kịch bản mẫu "Lot Start"**

```
[Start] > [Connect] > [Establish Comm S1F13] > [Request Online S1F17]
   > [Define S2F33] > [Link S2F35] > [Enable S2F37]
   > [Remote Command START, LOTID] > <Switch HCACK>
        |- 0, 4  > [Wait For CEID ProcessEnd | timeout 60 s]
        |             |- nhận được > [Assert LotId = LOTID] > [Pass]
        |             '- hết giờ   > [Fail "Không có ProcessEnd"]
        '- khác  > [Log lý do] > [Fail]

[On Alarm 9000] > [Remote Command STOP]        chạy song song, độc lập
```

`HCACK = 4` nghĩa là "đã nhận, làm sau" và là **thành công**; nhiều hệ thống hiểu nhầm thành từ chối. Kịch bản
mẫu nêu rõ chỗ này để dạy người mới.

### 3.7 Khác biệt giữa các khách hàng

Hồ sơ khách hàng là **lớp ghi đè**, không phải bản sao project. Sửa kịch bản gốc thì mọi khách hàng cùng
hưởng.

| Ghi đè được | Ví dụ |
| --- | --- |
| Định danh | CEID ProcessEnd là 1001 ở khách A, 30021 ở khách B. VID, ECID, RPTID, ALID và tên lệnh cũng vậy |
| Model, phiên bản, ai điều khiển máy | Ở khách B, máy này là máy thật |
| Link: timer, Device ID, vai Active/Passive, đường nối | Khách B đặt T3 = 120 s |
| Tham số node | Khách A bắt buộc thêm `CPNAME = OPERATOR` |
| Bật/tắt node | Khách B bỏ bước S1F17 |
| Chọn sub-graph | Khách A dùng "PP-SELECT rồi START", khách B dùng "START kèm PPID" |
| Phản hồi lệch chuẩn | S2F42 của khách B thiếu danh sách tham số |

Hai dòng cuối không cần cơ chế riêng: node "Run scenario" và "On message" cũng chỉ là node có tham số và bật
tắt được.

**Sửa khi đang chọn khách hàng.** Studio so cái người dùng vừa viết với cái khách đó đang thấy. Phần nào khác và
thuộc bảng trên thì vào hồ sơ của khách; tên, cấu trúc graph, vị trí, ghi chú, việc thêm hay bớt thì áp dụng cho
mọi khách. Đưa một ô về đúng giá trị gốc thì ghi đè của ô đó tự mất. Kết quả luôn là: khách thấy đúng cái vừa
viết. Nếu không thể, ví dụ hai event cùng một CEID, thì thay đổi bị từ chối (`SGS0016`).

**Đổi số thì đổi ở mọi chỗ nói tới máy đó**: trong định nghĩa máy, và trong các ô của node có kiểu là event,
biến, alarm, report hay lệnh. Chữ trong SML và giá trị đem ra so sánh thì giữ nguyên như người viết đã viết.

Khi chọn khách hàng, node bị ghi đè có dấu trên góc, và xem được khác biệt so với gốc: trong inspector từng ô, và ở
trang "Khách hàng" cả bảng, mỗi dòng có giá trị của khách, giá trị gốc và nút trả về như mọi khách.

---

## 4. Tích hợp SECS/GEM, i18n và MCP

### 4.1 Luồng dữ liệu tổng thể

```
 Người dùng                                             AI agent
     |                                                      |
     v                                                      v
 Graph Editor / Top-Down 3D                             MCP server
     |            ^                                      |     ^
     | lệnh sửa   | ProjectChanged            lệnh sửa   |     | trạng thái, trace
     v            |                                      v     |
 +--------------------------- Application ------------------------------+
 |  ProjectSession: project, Revision, undo, kiểm tra, hồ sơ khách hàng |
 +----------------+------------------------------------^----------------+
                  | Run: ảnh chụp bất biến             | TraceEvent
                  v                                    |
              Simulation: trình chạy graph, đồng hồ ---+--> TraceStore --> 3D, Graph, bảng trace
                  | INodeExecutor                      ^
                  v                                    | frame hai chiều
              SecsGem: GemHost, GemEquipment ---- cáp ảo / TCP
```

| Bước | Từ | Đến | Mang gì | Luồng xử lý |
| --- | --- | --- | --- | --- |
| 1 | GUI, MCP | Application | Lệnh sửa + `Revision` | Một hàng đợi, xử lý tuần tự |
| 2 | Application | GUI, MCP | `ProjectChanged` | Chuyển về Dispatcher ở phía UI |
| 3 | Application | Simulation | Ảnh chụp project đã áp hồ sơ | Sửa graph lúc đang chạy không ảnh hưởng lần chạy đó |
| 4 | Simulation | SecsGem | Yêu cầu thực hiện node | Async; mỗi nhánh Fork là một luồng logic |
| 5 | SecsGem | TraceStore | Frame, đổi trạng thái | Một `Channel`, một nơi ghi, đánh số thứ tự |
| 6 | TraceStore | UI | Lô sự kiện, tối đa 30 lần/giây | UI chậm thì gộp; trace đầy đủ vẫn giữ |

### 4.2 Bộ chuyển đổi SECS/GEM

**Cáp ảo** (`SimulatedCableTransport`, cài đặt `ISecsTransport`). Mỗi lần kết nối tạo cặp pipe mới. Bên
Passive phải đang chờ thì bên Active mới nối được, như ổ cắm thật. Trên cáp có thể thêm độ trễ, cắt giữa
chừng, làm hỏng nội dung hoặc dừng giữa frame để kiểm tra T8.

**Trace.** Encoder ghi và flush đúng một frame mỗi lần, dưới một khóa và trong luồng của người gửi. Vì vậy:

- Bắt được từng frame gửi, kể cả Select và Linktest.
- Gắn được frame với node đã gửi nó, qua `AsyncLocal`. Reply ghép với request bằng system bytes, **kèm link và
  chiều gửi**: hai đầu cùng đếm từ 1 thì trùng số ngay.
- Với link TCP ra ngoài, chiều nhận được cắt thành frame theo 4 byte độ dài ngay khi byte tới, và ghi vào trace
  trước khi thư viện đọc được trọn frame. Không cần giải mã.

Trace giữ **byte thô** và chỉ dựng SML khi có người xem. Không giữ `SecsMessage`, vì bộ nhớ của nó được trả về
pool ngay sau khi xử lý.

**Phản hồi theo khách hàng.** Studio đăng ký trước một `ISecsMessageRouter` bọc ngoài bảng định tuyến có sẵn.
Node "On Message" hoặc ghi đè của khách hàng được hỏi trước; không có thì trả về GEM chuẩn. Nhờ vậy giả lập
được máy lệch chuẩn mà không sửa thư viện.

**Thời gian.** Đồng hồ mô phỏng là một `TimeProvider` có tốc độ 0 (dừng), 1x đến 20x. T3–T8, Linktest và Delay
cùng theo nó, nên thử T3 = 45 s ở 20x mất hơn 2 giây.

- Có link TCP ra ngoài thì khóa ở 1x và Pause chỉ dừng graph, vì đồng hồ phía bên kia không dừng theo.
- Quy tắc nhanh cho trần tốc độ: không quá 20x. Đã đo: 200x vẫn đạt, 500x thì hỏng vì T6 = 5 s chỉ còn 10 ms
  thật. Đầy đủ: `k ≤ T_nhỏ_nhất / (10 · RTT thực)`, để độ trễ thật của máy không làm timer hết hạn oan.

**Đóng vai.** Mỗi endpoint là Simulated hoặc External:

| HOST | Equipment | Dùng để |
| --- | --- | --- |
| Simulated | Simulated | Học, thiết kế, kiểm thử tự động |
| Simulated | External | Kiểm thử phần mềm điều khiển máy thật |
| External | Simulated | Kiểm thử MES thật khi chưa có máy |

### 4.3 i18n

| Hạng mục | Thiết kế |
| --- | --- |
| Đăng ký | `services.AddStringLocalizer(...)` với `FromJson`, sau đó `UseWpfLocalization()`. Chỉ dùng đường DI, không trộn với `Application.UseStringLocalizer` |
| Tệp | Mỗi module một cặp `vi-VN` và `en-US`: Shell, TopDown, Graph, Nodes, Diagnostics, Mcp. Build Action là `EmbeddedResource` |
| XAML | `{i18n:StringLocalizer Text='…'}`; tên node, trạng thái, enum dùng `BindText` |
| C# | `ICompositeStringLocalizer` |
| Đổi ngôn ngữ | `ILocalizationCultureManager.SetCulture`, áp ngay, không mở lại cửa sổ |
| Engine và Application | **Không sinh câu chữ.** Chỉ phát mã và tham số, ví dụ `SGS2001 {ceid}`; UI dịch lúc hiển thị |
| Nhãn trên lớp 3D | Dựng lại khi ngôn ngữ đổi, vì vẽ bằng code chứ không qua XAML |
| Không dịch | `S2F41`, `HCACK`, SML, tên item, tên chuẩn của bản tin |
| Kiểm tra tự động | Test so khóa giữa hai ngôn ngữ; thiếu khóa thì CI đỏ |

Vì trace và lỗi lưu bằng mã, một trace chạy bằng tiếng Việt mở ra bằng tiếng Anh vẫn đúng.

### 4.4 MCP

`Barbatos.Wpf.Core` cho Studio hai thứ: host và DI để chạy server bên trong ứng dụng, và phía client cho panel
AI. Phần server là lớp mới của Studio, dùng cùng phiên bản SDK mà Wpf.Core mang theo.

```
Claude Code, Claude Desktop, Cursor
        | stdio
        v
 Mcp.Bridge.exe --- named pipe, chỉ user hiện tại ---> McpServer trong SecsGemStudio
        ^                                                     |
        | stdio                                               v
 Panel AI trong app                              Application.Abstractions
 (IMcpServerRegistry, IAiAgentFactory)
```

- `IMcpServerRegistry` chỉ nối được stdio hoặc HTTP, nên panel AI trong app cũng đi qua Bridge. Agent trong và
  ngoài app dùng cùng một đường, chỉ phải kiểm thử một lần.
- Không mở cổng TCP. Named pipe giới hạn cho đúng người dùng Windows đang đăng nhập.
- Panel AI dùng khóa API của chính người dùng và giữ chế độ hỏi trước khi chạy tool, đúng nguyên tắc của
  `Barbatos.Wpf.Mcp`.
- Giữ `ModelContextProtocol.Core` ở 2.4.1. Bản 2.5.0 đòi `Microsoft.Extensions.*` 11.0, lệch với dòng 10.0 mà
  Wpf.Core dùng cho `net10.0`.

**Tool**

| Tool | Việc | Quyền |
| --- | --- | --- |
| `project_get`, `equipment_get`, `scenario_get`, `customer_get` | Đọc project, máy, kịch bản, hồ sơ | Tự do |
| `node_catalog` | Loại node, cổng, tham số | Tự do |
| `message_search` | Tra catalogue SECS | Tự do |
| `project_validate` | Kiểm tra, trả mã lỗi | Tự do |
| `project_apply_edits` | Loạt sửa node, edge, endpoint, link; có `baseRevision` và `dryRun` | Sửa được, hoàn tác được |
| `run_start`, `run_wait`, `run_stop` | Chạy kịch bản, chờ kết quả | Tự do với link trong bộ nhớ |
| `run_breakpoints`, `run_pause`, `run_continue` | Cho lần chạy tạm dừng trước một node, rồi chạy tiếp: tới hết, tới một node, hoặc đúng một node | Tự do với link trong bộ nhớ, và chỉ với lần chạy do agent bắt đầu |
| `run_do` | Làm ngay một việc trong lần chạy: phát event, bật alarm, gửi lệnh, cắt cáp | Tự do với link trong bộ nhớ |
| `trace_query` | Lọc trace theo link, SxFy, node, thời gian; có phân trang | Tự do |
| `customer_export` | Xuất `.sgspkg` | Hỏi người dùng |

Các tool đọc, sửa và chạy đều nhận thêm `customer`. Agent sửa cho một khách bằng đúng những lệnh sửa bình thường,
viết trên project mà khách đó thấy, nên không có tool riêng để sửa hồ sơ.

**Quy tắc an toàn**

1. **AI không tự nối được với thiết bị thật.** Link TCP có công tắc "cho phép" mà chỉ con người bật trong giao
   diện, và tự tắt khi đóng app hoặc mở project khác. Một `S2F41 START` gửi nhầm vào máy thật là sự cố sản xuất.
2. `baseRevision` cũ thì từ chối cả loạt, để AI không đè lên phần người dùng vừa sửa.
3. Một loạt sửa hoặc vào hết, hoặc không vào gì.
4. Mọi thay đổi của AI có nhãn riêng trong lịch sử và sáng trên graph vài giây.
5. Tool chỉ đọc và ghi trong thư mục project đang mở.
6. Chữ trong trace (terminal message, tên lot) là dữ liệu từ bên ngoài; tool trả về trong trường dữ liệu có
   đánh dấu, không trộn vào phần hướng dẫn.

**Vòng làm việc mẫu của agent**: `node_catalog` → `project_apply_edits` với `dryRun` → sửa lỗi theo mã →
`project_apply_edits` → `run_start` → `run_wait` → `trace_query` → sửa tiếp.

---

## 5. Kế hoạch thực hiện chi tiết

### 5.1 Chiến lược kiểm thử

| Tầng | Cách kiểm thử | Chạy ở đâu |
| --- | --- | --- |
| Domain, Application | Unit test; mỗi lệnh có test áp rồi hoàn tác về đúng trạng thái cũ | Linux, Windows |
| Simulation, SecsGem | HOST và máy thật của thư viện trên cáp ảo, với `FakeTimeProvider`; không chờ đồng hồ thật | Linux, Windows |
| Persistence | Ghi, đọc lại, so sánh; tệp mẫu của từng `SchemaVersion` | Linux, Windows |
| Mcp | Client SDK thật gọi server qua pipe | Windows, Linux |
| Presentation | ViewModel bằng unit test; toán camera là hàm thuần; vài test giao diện | Windows |
| Kiến trúc | Test cấm tham chiếu sai tầng | Linux, Windows |

### 5.2 Rủi ro

| Rủi ro | Mức | Cách giảm |
| --- | --- | --- |
| `Viewport3D` không đạt mục tiêu khung hình | Trung bình | Đo ở Giai đoạn 0 trước khi thiết kế chi tiết; gói tin có thể chuyển sang lớp 2D phủ, cảnh vẫn là `Viewport3D` |
| API `Barbatos.SecsGem` còn đổi khi ở 0.x | Trung bình | Chỉ project `SecsGem` chạm vào thư viện |
| Graph quá phức tạp với người không lập trình | Trung bình | Kịch bản mẫu, sub-graph, chế độ chỉ xem |
| Engine diễn giải khác thiết bị thật của khách | Trung bình | So trace mô phỏng với log thật của khách khi có. Thư viện tự ghi là chưa được đối chiếu với văn bản chuẩn SEMI |
| Tên khách hàng và địa chỉ máy lọt ra ngoài | Cao | Xuất theo từng khách; dữ liệu mẫu trong repo chỉ dùng tên giả |

### 5.3 Plan triển khai

Mỗi giai đoạn kết thúc bằng thứ chạy được và một điểm duyệt. Chưa ghi số ngày vì chưa có cơ sở đo; sau Giai
đoạn 0 mới ước lượng được.

**Giai đoạn 0. Thử nghiệm khả thi** (code dùng một lần, không đưa vào sản phẩm)

| Việc | Đạt khi |
| --- | --- |
| 0.1 HOST và máy trong hai container con, nối bằng cáp ảo | Đi hết S1F13, S2F41, S6F11; cắt cáp rồi tự nối lại |
| 0.2 Trace tại cáp | Mỗi frame gắn đúng node và ghép đúng request/reply |
| 0.3 Cảnh 3D với 50 máy, 128 gói tin | Đạt mục 3.4 trên một máy văn phòng của nhóm |
| 0.4 MCP server qua named pipe và Bridge | Claude Code gọi được một tool đọc |
| 0.5 Nodify với cổng có kiểu | 200 node, kéo thả mượt, chặn nối sai kiểu |

*Điểm duyệt: xem kết quả đo ở mục 5.4, chốt lại các quyết định ở mục 6.*

**Giai đoạn 1. Nền móng**
- Tạo solution, quản lý phiên bản tập trung, CI Windows và Linux, test kiến trúc.
- `Domain`, `Application` với đường lệnh, undo/redo, `Revision`, bộ kiểm tra hợp lệ.
- `Persistence` với `SchemaVersion` 1.
- *Đạt khi:* tạo, sửa, hoàn tác, lưu và mở lại một project hoàn toàn bằng test. **Đã đạt**, xem mục 5.5.

**Giai đoạn 2. Engine, chưa có giao diện**
- Đồng hồ, trình chạy graph, cáp ảo, trace, bộ node V1 trừ nhóm gây lỗi.
- *Đạt khi:* kịch bản "Lot Start" chạy trong test, gồm nhánh thành công, HCACK từ chối, hết giờ và alarm.
  **Đã đạt**, xem mục 5.6.

**Giai đoạn 3. Ứng dụng và Graph Editor**
- `App` trên `Barbatos.Wpf.Core`, i18n hai ngôn ngữ ngay từ màn hình đầu.
- Graph, inspector, bảng bản tin, bảng trace; Run, Pause, Step.
- *Đạt khi:* người chưa biết code vẽ, chạy và đọc được trace của "Lot Start". **Phần mềm đã xong**, xem mục
  5.7; điều kiện này cần một người dùng thật thử.

**Giai đoạn 4. Top-Down 3D**
- Cảnh, camera, trạng thái, hoạt cảnh gói tin, chọn đồng bộ, phát lại trace đã lưu.
- *Đạt khi:* giữ được ngân sách hiệu năng với dữ liệu thật từ Giai đoạn 2. **Phần mềm đã xong**, xem mục 5.8; số
  FPS trên máy văn phòng vẫn phải đo.

**Giai đoạn 5. MCP**
- Server, tool, chính sách quyền, Bridge, panel AI bằng `ConfigureMcp`.
- *Đạt khi:* agent tự dựng "Lot Start" từ mô tả tiếng Việt, chạy, tự sửa lỗi; người dùng hoàn tác được bằng
  một lần Ctrl+Z. **Phần mềm đã xong**, xem mục 5.9; chưa thử với một mô hình thật.

**Giai đoạn 6. Khách hàng và thế giới thật**
- Hồ sơ khách hàng, router bọc, node gây lỗi, link TCP có công tắc cho phép, xuất `.sgspkg`, Bridge chế độ
  không giao diện để chạy kịch bản trong CI.
- *Đạt khi:* một project chạy với hai hồ sơ khách hàng khác nhau; nối TCP thành công với `Samples.Equipment`.
  **Đã đạt**, xem mục 5.10; chưa thử với máy thật nào của nhà máy.

**Giai đoạn 7. Phát hành**
- Bộ cài, ba kịch bản mẫu có hướng dẫn, tài liệu người dùng song ngữ, skill cho AI agent.
- *Đạt khi:* cài trên máy sạch và làm theo hướng dẫn được mà không cần hỗ trợ. **Đã đạt trên Windows của CI**,
  xem mục 5.11; chưa có người dùng mới nào thử.

### 5.4 Kết quả Giai đoạn 0

| Việc | Kết quả |
| --- | --- |
| 0.1 Cáp ảo | **Đạt.** 5 máy × 8 nhánh song song, trên Linux và Windows. Cắt cáp khi đang có request: hai đầu cùng biết, link khác không ảnh hưởng, nối lại chỉ sinh một link mới. 20 máy × 16 nhánh cũng đạt |
| 0.2 Trace | **Đạt.** Mọi frame đúng node, mọi reply đúng request |
| 0.3 Cảnh 3D | **Đạt phần luồng UI** (0,3 ms, mục tiêu 8 ms). **60 FPS chưa kết luận được**, cần đo trên máy văn phòng |
| 0.4 MCP | **Đạt.** Claude Code gọi được tool đọc qua Bridge. Trên Windows, agent chờ khoảng 1,4 ms (trung vị) |
| 0.5 Nodify | **Đạt.** 200 node, 319 dây nối; kéo bằng chuột thật thì nối sai kiểu bị chặn và lý do hiện ra trước khi nhả chuột |

Số đo trên máy build Windows (4 nhân, không có card đồ họa):

| Phép đo | FPS | Luồng UI, trung vị | Luồng UI, 95% số khung |
| --- | --- | --- | --- |
| Cảnh 3D, 50 máy, 128 gói tin | 48,2 | 0,22 ms | 0,28 ms |
| Như trên, camera đang chuyển động | 52,1 | 0,33 ms | 0,45 ms |
| Graph 200 node, kéo khung nhìn ở zoom 0,8 | 42,1 | 0,60 ms | 0,89 ms |
| Graph, phóng to và thu nhỏ | 40,3 | 0,66 ms | 1,00 ms |
| Graph, kéo 25 node cùng dây nối | 33,1 | 1,96 ms | 2,58 ms |
| Cảnh 3D trong lúc agent đang hỏi | 47,9 | 0,20 ms | 0,24 ms |

**Cách đo trên máy văn phòng.** Từ Giai đoạn 4, Studio tự đo bằng cảnh thật của nó. Ở thư mục gốc của repo, chạy
lệnh dưới đây rồi để cửa sổ nằm trên cùng khoảng 30 giây. Kết quả nằm trong `floor.md`.

```
dotnet run --project apps/SecsGemStudio/src/App -c Release -- --measure .
```

**Những gì phải nhớ khi làm thật**

- Nodify 7.3 ghi trong tài liệu rằng lệnh nối xong truyền `Tuple`, nhưng thật ra truyền `ValueTuple`. Bắt sai
  kiểu thì không nối được mà cũng không báo gì.
- Mặc định, cú click đầu tiên vào Nodify làm khung nhìn nhảy về node đầu. Phải tắt `AutoFocusFirstElement` và
  `AutoPanOnNodeFocus`.
- Trên màn hình nhỏ hơn cửa sổ, WPF căn giữa theo kích thước được yêu cầu nên một phần cửa sổ nằm ngoài màn
  hình. Phải tự giới hạn theo vùng làm việc.
- Mở 200 node mất khoảng một giây, nên kịch bản lớn cần dấu hiệu đang tải.
- `MessageHeader` của `Core` khi đó không so sánh hay băm được. Đã sửa ở chương 178.

### 5.5 Kết quả Giai đoạn 1

| Việc | Kết quả |
| --- | --- |
| Vòng đời project | **Đạt.** "Lot Start" được dựng bằng 42 lệnh sửa, hoàn tác hết, làm lại hết, lưu, mở lại ở một phiên khác và giống hệt |
| Bộ node V1 | 45 loại node, trừ nhóm gây lỗi (Giai đoạn 6). Mới là khai báo cổng và trường; phần chạy là Giai đoạn 2 |
| Bộ kiểm tra | 26 mã lỗi, mỗi mã có ít nhất một ca kiểm thử |
| Sửa ngẫu nhiên | 16 ca, mỗi ca 300 lượt sửa: cái gì được chấp nhận thì lưu, mở lại giống hệt và hoàn tác được. Đã tìm ra một lỗi thật |
| Tệp mẫu schema 1 | `tests/Persistence.UnitTests/Fixtures/schema-1.sgs`, giữ nguyên mãi để bản sau còn đọc được |
| Tốc độ, 200 node | Một lần kéo node dưới 0,2 ms; kiểm tra hợp lệ khoảng 20 ms, nên giao diện phải gọi nó ngoài luồng UI |

### 5.6 Kết quả Giai đoạn 2

| Việc | Kết quả |
| --- | --- |
| "Lot Start" | **Đạt.** Bốn nhánh chạy trên giao thức thật: máy bắt đầu lô, máy từ chối (HCACK), không có event thì hết giờ, và alarm |
| Bộ node V1 | Cả 45 loại node đều chạy được, trừ nhóm gây lỗi (Giai đoạn 6) |
| Đồng hồ | Dừng, đi từng bước, 0,1x đến 20x. T3–T8, Linktest, Delay và Wait For cùng theo nó |
| Trace | Mỗi frame ghi link, chiều, node đã gửi và frame mà nó trả lời. Mỗi node ghi lúc bắt đầu và cổng đi ra |
| Link TCP, máy ngoài | Chưa có ở giai đoạn này, xem 5.10 |

**Các quy tắc của trình chạy**

- Một cổng ra báo trắc trở (`timeout`, `refused`) mà không nối đi đâu thì lần chạy hỏng với `SGS3005`. Cổng
  bình thường không nối thì nhánh đó kết thúc. Nhờ vậy người vẽ thiếu nhánh lỗi vẫn biết là có lỗi.
- **Wait For nhìn lại từ bước hỏi gần nhất trên nhánh của nó.** Máy có thể gửi event trước cả khi HOST nhận xong
  câu trả lời S2F42; chỉ nhìn về sau thì sẽ lỡ. Một frame đã được một Wait For nhận thì Wait For sau trên cùng
  nhánh không nhận lại.
- Join chờ mọi nhánh còn có thể tới nó, không đếm số dây. Hai Join dẫn vòng vào nhau thì cái có người đứng
  trước được đi.
- HCACK 0 và 4 đều đi ra cổng `done`: 4 nghĩa là máy đã nhận và sẽ báo xong bằng event.
- Đi quá 10.000 bước mà không chờ gì thì dừng với `SGS3011`.
- "On Message" được hỏi trước bảng định tuyến chuẩn. Nó không nối Reply thì GEM chuẩn vẫn trả lời.
- Engine chỉ phát ra mã và tham số. Câu chữ là việc của giao diện.

Trong lúc làm đã tìm ra một lỗi của thư viện: bộ đọc SML bỏ mất nội dung của bản tin viết trên một dòng. Đã sửa
ở chương 182.

### 5.7 Kết quả Giai đoạn 3

| Việc | Kết quả |
| --- | --- |
| Cửa sổ | Mở mẫu "Lot Start", sửa, chạy, đọc trace. Đã thử bằng chuột và phím, và bằng `--self-check` ở cả hai ngôn ngữ |
| Graph | Cổng có kiểu và màu, tìm bước bằng Space, nhóm, sao chép, lý do hiện ngay khi kéo dây sai |
| Inspector | Trường nào có sẵn trong khai báo của máy thì là danh sách để chọn; gõ sai thì nói ngay tại trường đó |
| Máy | Sáu bảng: biến, hằng số, event, report, alarm, lệnh. Dòng chưa hợp lệ có màu đỏ và chưa được ghi nhận |
| Bản tin | 514 bản tin của chuẩn, mỗi bản tin có sẵn ví dụ SML để sửa rồi đưa vào kịch bản hoặc cất vào project |
| Trace | Mỗi bản tin một dòng, SML ở bên cạnh; bấm một dòng thì bước đã gửi nó sáng trên canvas |
| Ngôn ngữ | Tiếng Anh và tiếng Việt, đổi ngay khi đang chạy. Test bắt mọi khóa bị thiếu |

**Khác với bản thiết kế**

- Cảnh 3D chưa có, nên giữa màn hình là hai trang: kịch bản và máy. Giai đoạn 4 đặt cảnh vào phía trên kịch
  bản.
- "Khách hàng" trên thanh công cụ và panel AI chờ Giai đoạn 6 và 5. Nay cả hai đã có.
- Giao diện dùng bộ Fluent tối có sẵn trong .NET. Chưa có bản sáng.

**Những gì phải nhớ**

- WPF hủy container theo kiểu đồng bộ. Service nào trong container chỉ có `IAsyncDisposable` thì app hỏng lúc
  tắt, và lỗi đó không hiện ra ở đâu ngoài nhật ký.
- Phần trang trí của Nodify mặc định không thu phóng theo canvas. Khung nhóm phải đặt lại `RenderTransform`.
- `ToolBar` và `Menu` của WPF có vùng focus riêng, nên ô đang gõ không mất focus khi bấm nút trên đó và chữ
  đang gõ không được ghi nhận. Cửa sổ dùng nút thường, và mỗi phím tắt chung đều kết thúc việc gõ trước.

### 5.8 Kết quả Giai đoạn 4

| Việc | Kết quả |
| --- | --- |
| Cảnh | Sáu mẫu máy và host, đèn theo sáu trạng thái, link xám, vàng, xanh hoặc đỏ đứt. Nhãn chữ là lớp 2D ở trên |
| Đường link | Mỗi link có làn riêng: 50 link không đè nhau, không cắt nhau, không xuyên qua máy nào |
| Gói tin | Phát lại trace, mỗi bản tin 600 ms. Trả lời chỉ đi khi câu hỏi đã tới nơi, và đèn chỉ đổi khi bản tin trước nó đã tới |
| Camera | Kéo, lăn chuột quanh con trỏ, nghiêng 45–89°, bay tới máy trong 250 ms, theo dõi link đang có bản tin |
| Chọn đồng bộ | Bấm gói tin trên sàn thì dòng trace và bước đã gửi nó cùng sáng, và ngược lại |
| Sắp xếp | Kéo máy bằng chuột (một bước hoàn tác), xếp tất cả vào hàng, máy mới đứng ở chỗ còn trống |
| Phát lại | Xem lại lần chạy vừa rồi từ đầu, từng bản tin một |

`--measure` chạy 50 máy bằng engine thật, mỗi link ba câu hỏi một lượt. Trên Linux dưới Wine, 4 nhân, **không
có card đồ họa** (nên chỉ có 32 gói tin cùng lúc), cảnh đạt khoảng 50 hình mỗi giây.

**Khác với bản thiết kế**

- Đèn "có link, chưa giao tiếp" sáng vàng liên tục chứ không nháy. Đèn nháy bắt cửa sổ vẽ mãi, kể cả khi không
  có gì chuyển động.
- Khi nhiều bản tin chờ trên một link thì chúng đi nhanh dần, tối đa gấp ba. Quá 40 bản tin thì gộp thành một
  khối có số.
- Chưa mở lại được một trace đã cất thành tệp. Chỉ phát lại được lần chạy đang có trong cửa sổ.

**Những gì phải nhớ**

- Khi chỗ vẽ có hạn, link nào chờ lâu nhất phải được đi trước. Nếu đi theo thứ tự thì các link cuối không bao
  giờ có gói tin nào, và đèn của chúng đứng yên. Phép đo 50 máy tìm ra lỗi này, không phải test.
- Dải link nằm sát sàn, nên `NearPlaneDistance` phải theo khoảng cách của camera. Để mặc định thì link nhấp
  nháy với sàn.

### 5.9 Kết quả Giai đoạn 5

| Việc | Kết quả |
| --- | --- |
| Server | Chạy trong Studio, trên named pipe chỉ người dùng hiện tại mở được. Nhiều agent cùng lúc |
| Tool | Mười một tool ở mục 4.4, trừ các tool `customer_*` của Giai đoạn 6 |
| Quyền | Người dùng chọn: không làm gì, chỉ đọc, hoặc sửa và chạy. Lựa chọn được nhớ |
| Loạt sửa | Vào hết hoặc không vào gì, `dryRun`, `baseRevision`. Báo lỗi kèm số thứ tự của lệnh sửa bị sai |
| Bố cục | Agent không thấy canvas nên không phải cho tọa độ. Bước mới và máy mới tự có chỗ, cái cũ đứng yên |
| Trang "AI agent" | Ai đang kết nối, được phép làm gì, đã gọi gì, và lệnh đăng ký với Claude Code |
| Trên graph | Bước agent vừa sửa sáng bốn giây. Mỗi loạt là một bước hoàn tác, có tên agent |

Test dựng "Lot Start" từ project trống chỉ bằng tool và JSON: chạy thử và gặp lỗi, sửa, chạy thật, đọc trace,
tìm ra chỗ sai trong đường dẫn, sửa lại và chạy đạt. Ngoài test, Bridge bản Windows đã nối vào cửa sổ đang mở
dưới Wine, sửa và chạy kịch bản mẫu.

**Khác với bản thiết kế**

- **Chưa có khung chat trong app** bằng `ConfigureMcp`. Agent dùng Studio từ Claude Code hoặc một client khác.
- **Chưa thử với một mô hình thật.** Test đóng vai agent theo một kịch bản cố định, nên nó cho thấy tool đủ dùng,
  chứ chưa cho thấy một mô hình tự tìm được đường.
- Agent không dừng được lần chạy do người dùng bắt đầu.
- Đặt link TCP bằng tool bị từ chối hẳn. Từ Giai đoạn 6, bắt đầu một kịch bản có link TCP cũng vậy.

**Những gì phải nhớ**

- Tool được viết tay chứ không sinh từ method. SDK chỉ báo "có lỗi" khi tham số sai, và agent không biết lý do
  thì thử lại y như cũ.
- Tên trường lạ trong JSON bị từ chối. Nếu bỏ qua, agent tưởng nó đã được ghi nhận.
- Hai Studio trên cùng một pipe thì mỗi bên nhận một nửa số agent. Vì vậy Studio mở trước giữ pipe.
- Bước mới có thể nằm ngoài phần canvas đang nhìn thấy. Canvas không tự nhảy tới đó, vì người dùng có thể đang
  làm việc; phím F hiện toàn cảnh.

### 5.10 Kết quả Giai đoạn 6

Xong. Mẫu "Lot Start" có sẵn hai khách hàng để thử, và cả hai đều chạy đạt.

| Việc | Kết quả |
| --- | --- |
| Hồ sơ khách hàng | Lớp ghi đè theo mục 3.7, một tệp cho mỗi khách, chỉ ghi phần khác. Project cũ mở được như trước |
| Chạy | Một project chạy với hai khách hàng trong cùng một test, qua giao thức thật: khác CEID, VID, tên lệnh và tham số lệnh |
| Agent | Đọc, sửa, kiểm tra và chạy như một khách hàng |
| Link TCP | HOST của Studio chạy với `Samples.Equipment` thật qua TCP: Select, S1F13, đặt report, `START`, event kết thúc lô |
| Gói `.sgspkg` | Xuất project như một khách thấy, không có khách nào khác trong đó. Cùng một project luôn cho ra cùng một tệp |
| Chạy không giao diện | `SecsGemStudio.Bridge run`, trên Windows và Linux, có báo cáo JUnit và mã thoát 0, 1, 2 |
| Node gây lỗi | Năm loại: Không trả lời (T3), Trả lời muộn, Làm hỏng nội dung (S9F7), Dừng giữa bản tin (T8), Cắt cáp |
| Giao diện | Chọn khách hàng trên thanh công cụ, trang "Khách hàng", dấu màu hồng trên canvas và inspector, công tắc "Máy thật", mở và xuất gói |

**Giao diện khách hàng hoạt động thế nào**

- Danh sách trên thanh công cụ là công tắc duy nhất. Canvas, inspector, sàn, lỗi và lần chạy đều theo nó. Mở project
  khác thì trở về "Chung cho mọi khách".
- Đang xem như một khách thì có dải nhắc phía trên canvas: phần nào chỉ riêng khách này, phần nào đổi cho mọi khách.
- Gói luôn được xuất đúng như đang xem.
- **Gói chỉ rời Studio khi con người chọn nơi lưu.** Agent gọi `customer_export` thì hộp thoại lưu mở ra, có tên
  agent trên tiêu đề. Mỗi lần chỉ có một câu hỏi, và agent chờ tối đa 50 giây.

**Node gây lỗi hoạt động thế nào**

- Node chỉ **đặt sẵn** lỗi rồi đi tiếp ngay. Lỗi xảy ra khi bên được chọn gửi đúng bản tin đó, bao nhiêu lần thì do
  ô "Số lần". Hai đầu link là thư viện nguyên bản và không biết gì.
- Trên sàn, chỗ xảy ra lỗi có dấu đỏ trên link, kèm tên bản tin và điều đã xảy ra.
- Cắt cáp có hai kiểu. Hai đầu biết ngay, như khi switch tắt; hoặc không ai biết, như khi dây tuột ở giữa: lúc đó chỉ
  Linktest hay T3 mới phát hiện, và cắm lại kịp thì không mất gì, như TCP thật.
- Trace ghi một dòng riêng cho mỗi lỗi. Bản tin bị giữ lại hay bị dừng giữa chừng thì **không** được tính là đã gửi.

**Link TCP hoạt động thế nào**

- Một đầu, hoặc cả hai đầu, nằm trong Studio. Đầu ở ngoài thì Studio không tạo gì cả. Node nào cần đầu đó làm việc
  thì là lỗi `SGS2015` ngay khi vẽ, trước khi chạy.
- **Công tắc cho phép** tắt khi mở app, không lưu ở đâu, và chỉ con người bật. Tắt nó thì lần chạy đang ở ngoài dừng
  ngay. Không có tool MCP nào biết tới công tắc này, và có test kiểm tra điều đó.
- **Nó cho phép từng địa chỉ, không phải cho phép tất cả.** Hộp thoại liệt kê các địa chỉ sẽ tới, và chỉ những địa chỉ
  đó được phép. Ai đó, kể cả agent, đổi địa chỉ sau khi đã bật thì Studio hỏi lại. Mở project khác thì tắt.
- **Agent không được bắt đầu** một kịch bản có link TCP, kể cả khi công tắc đang bật: người bật nó cho việc của mình.
  Agent vẫn đọc được trace của lần chạy đó.
- Đồng hồ là đồng hồ thật: tốc độ khóa ở 1x, Pause chỉ dừng graph.
- Hết lần chạy thì Studio gửi `Separate.req` rồi mới đóng. Đang cắt cáp hoặc đã có người kết nối thì ai gọi tới cũng
  bị từ chối ngay, không phải chờ.
- Máy ngoài có thể tự mở lời bằng S1F13 hoặc chờ HOST. Studio chờ 2 giây sau khi chọn link rồi đi tiếp.
- Không kết nối được thì trace nói lý do bằng `SGS3015`: bị từ chối, không ai trả lời, không ai gọi tới, hoặc có
  người nhưng Select không thành.

Trong lúc làm đã tìm ra một lỗi của thư viện: bản tin gửi ngay trước khi đóng kết nối TCP bị mất 9 trên 10 lần. Đã
sửa ở chương 190.

**Gói và chạy không giao diện**

- Gói là zip của đúng những tệp trong thư mục project. Khi mở, app chỉ đọc vào bộ nhớ những tên tệp mà project có,
  tối đa 64 MB và 10.000 tệp. Không giải nén gì ra ổ đĩa.
- Mở gói thì được một project mới, chưa lưu ở đâu. App không ghi ngược vào gói.
- Tên và ghi chú trong kịch bản đi theo gói. Nếu ai đó viết tên khách khác vào ghi chú thì app không biết được.
- Chạy không giao diện nằm trong Bridge, vì đó đã là chương trình dòng lệnh đi kèm app. Khi phục vụ agent thì nó
  vẫn chỉ chuyển byte như trước.
- Tốc độ mặc định là 10x, không phải 20x, vì máy CI có thể đang bận việc khác.
- Không bao giờ nối ra máy thật. Kịch bản có link TCP bị bỏ qua, hoặc thất bại nếu được gọi đích danh.
- Kịch bản được kịch bản khác gọi thì không chạy riêng, trừ khi được gọi đích danh.

**Những gì phải nhớ**

- Ghi đè cho thứ project không còn (sau khi merge, chẳng hạn) là cảnh báo `SGS5001`, không phải lỗi: nó không làm
  gì cả, và kịch bản vẫn chạy được.
- Lỗi thật sự của một khách, ví dụ trùng CEID, chỉ thấy khi nhìn project như khách đó. Vì vậy mỗi khách có danh
  sách lỗi riêng.
- Một test sửa ngẫu nhiên 300 lần cho một khách, và làm y như vậy trên một bản sao không có khách nào. Hai bên phải
  luôn giống nhau. Test này đã tìm ra lỗi khi lưu một ô mà khách để trống.

### 5.11 Kết quả Giai đoạn 7

| Việc | Kết quả |
| --- | --- |
| Ba kịch bản mẫu có hướng dẫn | Xong |
| Bộ cài và bản portable | Xong. CI cài, dùng và gỡ thử trên Windows ở mỗi lần push |
| Tài liệu người dùng song ngữ | Xong. Mở bằng F1, không cần mạng |
| Skill cho AI agent | Xong. Đi kèm Studio, mọi ví dụ trong đó đều chạy trong test |

**Kịch bản mẫu và hướng dẫn**

- "Lô đầu tiên": chạy, đọc trace, chạy từng bước, làm máy từ chối, hoàn tác, vẽ thêm một alarm, xem như một khách,
  lưu.
- "Hai máy, một lô": hai link cùng lúc, alarm giữa chừng, HOST quyết định lô đi tiếp hay dừng.
- "Khi đường truyền có sự cố": không trả lời (T3), nội dung hỏng (S9F7), đứt cáp giữa lô, và HOST nên làm gì.
- Hướng dẫn là một thẻ ở cột trái, đi cùng project mẫu. Nó chỉ chỗ và **tự biết khi nào bước đó đã làm xong**. Nó
  không làm thay và không chặn ai: "Tiếp tục" lúc nào cũng bấm được.
- Test làm theo từng hướng dẫn, đúng từng chữ, bằng cả hai ngôn ngữ. Chữ in đậm phải là chữ có thật trên cửa sổ. Test
  này đã tìm ra một chỗ sai: hướng dẫn bảo đặt T3 bằng 3 giây, trong khi Studio đòi T3 phải lớn hơn T6.
- Hộp hỏi là của Studio, không phải của Windows: đúng ngôn ngữ đang chọn, nút ghi rõ việc sẽ làm. Việc không lấy lại
  được có nút đỏ và không bao giờ là nút mặc định.

**Bộ cài**

- `eng/Build-Installer.ps1` tạo bộ cài và một bản `.zip` không cần cài. Trong cả hai đã có .NET, nên máy không cần có sẵn
  gì.
- Bộ cài do `barbatos-pack` tạo, là engine đóng gói chung của Barbatos Labs, từ hồ sơ
  `packaging/Barbatos.SecsGemStudio.json`. Engine nằm trên feed riêng: máy nào không có token thì chỉ tạo được bản `.zip`,
  và script nói rõ lý do.
- `packaging` chỉ chứa những gì đi vào bộ cài: hồ sơ, `identity.lock.json`, hình và bản dịch. Script nằm trong `eng`,
  phiên bản của engine nằm trong `.config`. Mọi ứng dụng của Barbatos Labs đều sắp như vậy.
- Bộ cài có tiếng Anh và tiếng Việt. Chọn tiếng nào lúc cài thì Studio nói tiếng đó.
- Không cần quyền quản trị: cài cho riêng người dùng. `/ALLUSERS` cài cho cả máy.
- Nhấp đúp tệp `.sgspkg` là mở được trong Studio.
- Cài bản mới đè lên bản cũ được, kể cả khi Studio đang mở. Việc này đã tìm ra một lỗi thật: khi Windows bảo đóng, WPF
  đóng ngay mà không chờ câu trả lời, nên việc chưa lưu sẽ mất. Giờ Studio từ chối đóng và hỏi trước.
- Gỡ thì xóa chương trình và log. Project và cài đặt của người dùng được giữ lại.
- **Chưa ký số**, nên Windows hiện cảnh báo SmartScreen khi chạy bộ cài. Muốn ký thì phải mua chứng thư ký mã.
- **Không tạo GitHub Release cho Studio**: mọi release của repo này đều khởi động workflow đẩy các package lên nuget.org.
- Giấy phép Inno Setup cho phép mọi mục đích sử dụng, và tác giả đề nghị công ty dùng cho mục đích thương mại mua giấy
  phép. Đây là quyết định của chủ dự án.

**Tài liệu người dùng**

- 13 trang, có đủ tiếng Anh và tiếng Việt: cài đặt, mười phút đầu tiên, cửa sổ và phím tắt, tự vẽ một kịch bản, khai
  báo máy, sự cố đường truyền, khách hàng, máy thật, build server, AI agent, mã lỗi, từ ngữ.
- F1 mở tài liệu đúng ngôn ngữ đang chọn. Các trang nằm cạnh chương trình, không có script và không cần mạng.
- Mỗi mã lỗi có một mục: nghĩa là gì và phải làm gì. Bấm vào mã ở trang "Vấn đề" là tới đúng mục đó.
- Test giữ cho tài liệu khớp với Studio: làm đúng theo trang "Tự vẽ một kịch bản" cho tới khi chạy đạt, so bản tin,
  phím tắt, mã lỗi và tùy chọn dòng lệnh với những gì có thật, và so hai ngôn ngữ với nhau. Đối chiếu như
  vậy đã tìm ra hai tên mẫu ghi sai, và một công tắc chỉ hiện khi cần mà tài liệu chưa nói.

**Skill cho AI agent**

- `.claude/skills/secsgem-studio`: từ project trống tới một lô chạy đạt, alarm giữa chừng, mất trả lời, một
  khách hàng có số khác, cách tìm lý do kịch bản không đạt, và những việc chỉ người dùng được làm.
- Mọi ví dụ là một phiên làm việc nối tiếp nhau. Test gửi từng ví dụ vào Studio theo đúng thứ tự rồi so kết quả.
  Các dòng của bảng "thấy gì, thường là do đâu" được làm cho xảy ra thật. Cách này đã tìm ra ba câu viết sai
  trước khi có ai đọc.
- Skill nằm trong chính MCP server của Studio (`ModelContextProtocol.Extensions.Skills`), nên agent nào kết nối cũng có
  sẵn và luôn đúng với bản Studio đang dùng. Người dùng không tải, không chép, không cập nhật. Trước đây trang "AI
  agent" có thêm một câu lệnh để chép skill; câu lệnh đó đã bỏ.
- Chương trình chưa biết skill qua MCP thấy nó như một tài nguyên, và phần hướng dẫn của server chỉ tới đó. Thư mục
  `skills` cạnh chương trình vẫn còn, cho chương trình chỉ nhận skill từ thư mục.
- Mỗi lần agent đọc skill đều hiện trên trang "AI agent". Quyền của agent không ảnh hưởng tới việc này, vì skill không
  chứa gì của project.
- Dùng bản 2.4.1 của package, đúng bản MCP mà `Barbatos.Wpf.Core` 2.6.0 dùng. Từ 2.5.0, package cần
  `Microsoft.Extensions.*` 11. Toàn bộ API về skill còn là thử nghiệm (MCPEXP005) và chỉ `Mcp` biết tới nó.
- Vẫn chưa thử với một mô hình thật. `.claude/evals/secsgem-studio.json` có sẵn năm yêu cầu để thử, kèm những gì
  một câu trả lời đúng phải có.

---

### 5.12 Vòng 2: kế hoạch sau lần dùng thử đầu tiên

Chủ dự án đã dùng thử bản đầu và nêu tám điểm. Rà mã cho thấy nguyên nhân của từng điểm:

| Người dùng thấy | Nguyên nhân |
| --- | --- |
| Panel không kéo, không đóng, không mở lại được | Cửa sổ là một `Grid` cố định |
| Gần như không có thao tác nhanh | Không có context menu nào, một nơi kéo và một nơi thả |
| Con trỏ chuột không đổi | Chỉ ba chỗ đặt `Cursor` |
| Kịch bản đang mở không được đánh dấu | Cây project chỉ biết "đang chọn", không biết "đang mở" |
| Khó thấy thẻ đang chọn | Viền chọn trùng màu với viền của thẻ đang chạy |
| Delay không có timer | Engine ghi thời điểm hết chờ vào trace, giao diện không dùng tới |
| Trace bắt đầu từ 00:00 | Trace hiện thời gian đã trôi qua |
| Máy chỉ chạy một lô | Mẫu gọi `START` một lần; biến của kịch bản dùng chung cho mọi nhánh |

| Giai đoạn | Nội dung | Đạt khi |
| --- | --- | --- |
| **8** | Thấy rõ: chọn, rê chuột, con trỏ, căn hình, đếm ngược, giờ thật và sắp xếp trong Trace | Bốn trạng thái (rê, chọn, mở, chạy) phân biệt được ngay |
| **9** | Thao tác nhanh: kéo thả, chuột phải, bảng lệnh, phím tắt, điểm dừng; thẻ Note; khung nhóm thật | Vẽ "Lot Start" chỉ bằng kéo thả từ trang máy và bản tin |
| **10** | Bố cục panel: kéo, đóng, mở lại, đặt lại mặc định, ba bố cục có sẵn | Đóng Studio rồi mở lại, bố cục vẫn như cũ |
| **11** | Phiên bản: kiểm tra bản mới, xem release note, cập nhật | Từ bản cũ lên được bản mới trên Windows của CI |
| **12** | Sản xuất liên tục: sản phẩm, lộ trình, kế hoạch, điều phối, dữ liệu riêng cho từng lô, panel Lots | Một ca tám giờ chạy nhanh mà bộ nhớ không phình |
| **13** | Ba dây chuyền mẫu: đóng gói chip, vòng lặp nhà máy wafer, SMT | Mỗi mẫu chạy không dừng, truy được từng sản phẩm |
| **14** | Hướng dẫn tương tác: làm tối cửa sổ, sáng chỗ cần bấm, bàn tay mẫu | Test làm theo từng bài bằng cả hai ngôn ngữ |

**Bố cục (10).** AvalonDock, chỉ `App` biết đến nó. Bố cục lưu theo người dùng, không nằm trong project. Tệp bố cục
hỏng thì quay về mặc định.

**Phiên bản (11).** Tag của Studio là `app-vX.Y.Z`, tag của các package vẫn là `vX.Y.Z`. Workflow NuGet chỉ chạy với
tag của package. Studio hỏi GitHub nhiều nhất một lần mỗi ngày, tắt được, không gửi gì về người dùng. Bộ cài tải về
phải đúng mã SHA-256 mà GitHub công bố. Phần này phải có trước tag đầu tiên: ai dùng bản không có nó sẽ không được báo
có bản mới.

**Sản xuất (12).** Một lô có nhận dạng, đơn hàng, điều độ, lịch sử qua từng công đoạn, vật liệu đã dùng và từng sản
phẩm với mã riêng. Sản phẩm có lộ trình; mỗi công đoạn có một nhóm máy, recipe, thời gian và tỉ lệ lỗi. Kịch bản vẫn là
sơ đồ người dùng vẽ, nhưng **chạy riêng cho từng lô trên từng máy**: thẻ dùng `{lot.id}`, `{unit.code}`. Mọi ngẫu nhiên
có seed, nên chạy lại ra cùng kết quả. Trace chỉ giữ phần gần nhất trong bộ nhớ, phần còn lại nằm trong tệp tạm.

**Mẫu (13).** Dựa trên quy trình tám bước đóng gói của SK hynix, sáu bước chính của ASML và một mô hình fab đã công bố
(209 bước xử lý, lô 24 wafer, 175 máy xử lý). Mẫu rút gọn còn 6 đến 10 công đoạn, và nói rõ là đã rút gọn. Dùng GEM cơ
bản; E87, E40 và E94 để lại vòng sau.

**Chung cho mọi giai đoạn.** Thứ làm được bằng chuột cũng làm được qua MCP và hoàn tác được. Định dạng tệp lên
`SchemaVersion` 2 đúng một lần, bản 1 vẫn mở được.

### 5.13 Kết quả Giai đoạn 8

**Bốn trạng thái, bốn dấu hiệu khác nhau.** Không dấu hiệu nào chỉ dựa vào màu:

| Trạng thái | Trên sơ đồ | Trong cây project | Trên mặt bằng |
| --- | --- | --- | --- |
| Rê chuột | Viền nhạt quanh thẻ, dây đậm lên | Nền sáng hơn | Tấm nền xám dưới máy hoặc link |
| Đang chọn | Khung xanh dương tách khỏi thẻ, dây hai phía đậm lên | Nền xanh | Tấm nền xanh dương |
| Đang mở | Tên kịch bản nằm trên đầu trang | Vạch xanh, chữ đậm | – |
| Đang chạy | Viền vàng cam, đồng hồ đếm ngược; mũi tên chạy trên dây vừa đi qua | – | Thanh tiến độ ở máy |

- Khung và đồng hồ nằm ngoài thẻ, nên không làm thẻ đổi kích thước và dây không nhảy.
- Độ dày của khung và cỡ đồng hồ bù theo mức zoom, nên cả sơ đồ 25 bước thu nhỏ vẫn đọc được.
- Cây project tách ba khái niệm: đang chọn, đang mở, và liên quan tới thứ đang chọn.
- Dây nối chọn được, có trang chi tiết riêng, bấm Delete để bỏ.

**Con trỏ.** Windows không có bàn tay mở và bàn tay nắm. `eng/make-hands.py` vẽ hai tệp `.cur` với ba cỡ 32, 48 và 64
điểm. Một `TabItem` có con trỏ thì mọi thứ trong tab cũng nhận con trỏ đó, nên con trỏ chỉ đặt ở phần đầu của tab.

**Đếm ngược.** Engine đã ghi thời điểm hết chờ (`NodeWaiting.Until`), giao diện nay dùng tới. Một nhịp chung mười lần
mỗi giây cập nhật đồng hồ, thẻ đang chờ và thanh tiến độ. Bước Delay không ghi thuộc máy nào, nên Studio đi ngược
đường luồng để tìm: nếu bước trước đó là việc của máy thì đây là thời gian máy làm việc, nếu là việc của HOST thì
không.

**Trace.** Giờ trong Trace là giờ thật lúc bấm Chạy cộng với đồng hồ mô phỏng, theo múi giờ của máy. Có ba cách hiện:
đủ phần nghìn giây, gọn tới giây, hoặc tính từ lúc bắt đầu. Khi tốc độ khác 1× hoặc có lúc tạm dừng, đồng hồ này lệch
với giờ thật, và thanh trên cùng nói rõ "giờ mô phỏng". Bấm vào tên cột để sắp xếp; dòng mới chèn đúng chỗ. AI agent
vẫn nhận số giây, kèm `startedAt` để nói cùng một giờ với người dùng.

**Căn hình.** Sơ đồ tự vừa khung khi cửa sổ đổi cỡ, cho tới khi người dùng tự kéo hoặc phóng to. Khi có bước nằm ngoài
tầm nhìn thì hiện bản đồ nhỏ.

**Test tìm ra hai lỗi trước khi có người gặp.** Dòng không có người gửi được xếp lên đầu vì khóa sắp xếp là một dấu
cách. Và trong một lần chạy bận rộn, mũi tên trên dây không bao giờ dừng, vì mỗi dây mới lại đặt lại bộ hẹn giờ.

**Còn thiếu.** Mặt bằng chiếu bản tin chậm hơn thực tế để kịp nhìn, còn thanh tiến độ theo đồng hồ thật của lần chạy.
Với bước chờ ngắn, máy có thể đã làm việc khi bản tin START còn đang bay. Nhịp chạy liên tục của Giai đoạn 12 phải
giải quyết chỗ này.

### 5.14 Kết quả Giai đoạn 9

Giai đoạn này chia làm sáu phần, mỗi phần một chương: 9a mô hình của ghi chú và khung, 9b ghi chú và khung trên bản vẽ,
9c kéo thả, 9d menu chuột phải, 9e điểm dừng và phím tắt, 9f nghiệm thu.

**Ghi chú và khung là dữ liệu của project, không phải của lần chạy.** Engine không đọc tới chúng. Tệp project vì thế lên
schema 2; tệp schema 1 vẫn mở được.

- Ghi chú gắn vào bước nào thì đi theo bước đó, trong lúc kéo chứ không phải sau khi thả. Bước bị xóa thì ghi chú ở lại.
- Khung là nơi các bước của nó đang đứng, nên khung không có vị trí riêng. Khung mất bước cuối cùng thì mất theo, vì
  không còn chỗ nào để vẽ nó.
- Khung thu gọn chỉ còn tiêu đề và một tấm thẻ. Dây từ ngoài vào kết thúc ở cạnh thẻ, dây giữa hai bước bên trong thì
  ẩn. Khi chạy, thẻ hiện trạng thái cấp bách nhất của các bước bên trong: hỏng, chờ, đang làm, xong.
- Ghi chú và tiêu đề khung viết ngay tại chỗ. Một lần viết là một lần sửa, nên Undo trả lại cả đoạn chữ.

**Bỏ cách kéo tối ưu của Nodify.** Mặc định Nodify chỉ báo vị trí mới khi thả chuột, nên khung và ghi chú đứng yên trong
lúc bước đang bị kéo. Tắt nó đi thì mọi thứ đi theo tay. Đo với 207 bước, mỗi lần chuột nhúc nhích luồng giao diện mất
4–11 ms khi kéo một bước, 20 ms khi kéo một khung và 27 ms khi kéo tất cả cùng lúc. Phần card màn hình phải làm thì chưa
đo: nơi đo là Wine, và ở đó mọi thứ được vẽ bằng CPU.

**Kéo thả: mỗi danh sách chỉ nói nó đang cầm gì, bản vẽ quyết định thứ đó thành gì.** Một dòng trong danh sách đưa ra một
`Dragged` (bước, bản tin, một phần của máy, máy, kịch bản, bản tin mẫu, ghi chú). `StepOffers` biết nó thành những bước
nào và điền được vào ô nào của một bước đã có. `ScenarioGraphViewModel.Aim` trả lời cho một điểm trên bản vẽ: dòng chữ
cạnh con trỏ, và các cách dùng. Không cách nào là không thả được, một cách là làm luôn, nhiều cách là một menu. Vì cả ba
đều không biết tới cửa sổ nên test thả được mọi thứ mà không cần chuột, và thêm một danh sách mới chỉ là thêm một `Dragged`.

- **Chỉ hỏi khi có gì để mất.** Thả một event lên bước chưa có event thì điền luôn. Bước đã có event khác thì menu hỏi:
  thay nó, hay thêm một bước phía sau.
- **Chen vào dây thì phải có chỗ.** Các bước phía sau dịch sang phải vừa đủ, cả những ghi chú và bước rời mà chúng sẽ đè
  lên. Tất cả nằm trong một lần sửa, nên Undo một lần là về như cũ.
- **Tham số được điền từ những gì project đã biết.** Kéo lệnh START ra thì có sẵn các tham số của nó. Tham số nào trùng
  tên với một biến của kịch bản thì nhận luôn biến đó: `LOTID` nhận `$lot`.
- **Bản tin kéo từ Trace biết nhiều hơn bản tin trong danh mục**: nó đi qua link nào, nói về CEID hay lệnh nào, và nội
  dung thật. CEID ở đây là con số trên đường truyền. Nếu hồ sơ khách hàng đã đổi số và máy không có số đó, ô event để
  trống chứ không đoán.
- **Dây thả lên thân một bước tự tìm cổng.** Nodify cho phép việc này bằng `AllowOnlyConnectors="False"`; chọn cổng nào
  thì `Fitting` quyết định, cùng một luật với lúc nối bằng tay.
- **Kéo dùng sự kiện `Preview`.** Ô chữ của WPF nuốt mất `DragOver` đi từ dưới lên, nên thả lên một ghi chú hay một ô trong
  bảng sẽ không ai hay. Bản vẽ chỉ tự cuộn khi con trỏ dừng ở mép nửa giây, nếu không thì chỉ kéo ngang qua mép là bản vẽ
  đã trôi mất.

**Làm bằng tay trong lúc chạy.** `ISimulationRun.DoAsync` nhận một node không có trong bản vẽ và làm ngay, bên cạnh những gì
kịch bản đang làm. Chỉ những loại node tự nó đã trọn một việc (`NodeType.IsDeed`): phát event, bật alarm, gửi lệnh, cắt
cáp. Node chờ, node lắng nghe và node rẽ nhánh đứng một mình thì vô nghĩa.

- Nó dùng biến của kịch bản đang chạy, nên `$lot` là lô hiện tại chứ không phải giá trị ban đầu.
- Nó không làm hỏng lần chạy. Lỗi của nó chỉ báo cho người vừa bấm, không phải lý do kịch bản không đạt.
- Trace có dòng riêng cho nó (`DoneByHand`) và các bản tin của nó không thuộc bước nào, để sau này đọc lại không ai nhầm
  đó là việc của kịch bản.
- Trước khi làm, nó được kiểm tra đúng như một bước trong bản vẽ, nên báo cùng mã lỗi.
- Cửa sổ và agent (`run_do`) đi cùng một đường, `IRunControl.DoAsync`. Lần chạy có nối ra ngoài Studio thì agent bị từ chối.

**Điểm dừng, "chạy tới đây" và đi từng bước là cùng một luật.** Node nào cũng đi qua `RunGate` trước khi bắt đầu, kể cả
node lắng nghe sau khi đã nghe được gì. Lần chạy vì thế luôn đứng lại *trước* một node, không bao giờ ở giữa nó.

- `ISimulationRun.StandsAt` nói lần chạy đang đứng trước những node nào, node đến trước nằm đầu. Hai nhánh song song có thể
  cùng đứng; F10 cho đúng node đầu tiên đi, và đồng hồ chạy cho tới khi node ấy xong hoặc có node khác vừa đến. Trước đây
  nhánh nào được đi là do luồng nào thức dậy trước.
- "Chạy tới đây" chỉ dừng một lần. Nếu trước đó lần chạy đã dừng ở chỗ khác thì đích cũ bị bỏ, vì người dùng sẽ quyết
  định lại từ chỗ đang đứng.
- Điểm dừng là của người đang tìm lỗi (`IBreakpoints`), không nằm trong project: không lưu, không gửi cho người khác, không
  có gì để Undo. Bước bị xóa rồi được lấy lại thì điểm dừng của nó vẫn còn. Mở project khác thì hết.
- Bản vẽ đi theo tới nơi lần chạy đứng lại, kể cả sang kịch bản được gọi bên trong, nhưng không đổi thứ đang chọn. Chạy
  xong thì nó quay về kịch bản đã được chạy, để lần F5 sau vẫn chạy đúng cái đó. Riêng khi không đạt thì ở lại chỗ lỗi.
- Agent dùng chung điểm dừng với người dùng, nên người dùng thấy được agent đang dừng ở đâu. Với lần chạy nối ra ngoài
  Studio thì agent không đặt được: đứng lại trước một máy thật cũng là làm một việc với máy đó.

**Menu chuột phải là dữ liệu.** Mỗi nơi có một lớp trong `Presentation/Menus` trả về danh sách `MenuEntry`: chữ, việc sẽ
làm, phím tắt, menu con. XAML chỉ nói lớp nào lo việc này (`Menu.Source`) và menu nói về cái gì (`Menu.About`). Mọi menu
vì thế trông như nhau, có đủ hai ngôn ngữ, và test chọn được một dòng theo chữ của nó mà không cần cửa sổ.

- **Menu mở ra thì thứ đó được chọn trước**, nên người dùng luôn thấy menu nói về cái gì. Nếu nó nằm trong nhiều thứ đang
  chọn thì menu nói về tất cả.
- **Việc chưa làm được vẫn hiện, kèm lý do** nếu lý do nằm ở lần chạy: "chỉ khi đang chạy", "nằm ngoài Studio". Việc không
  bao giờ có nghĩa với thứ đó thì không hiện.
- **Kéo chuột phải vẫn là di chuyển bản vẽ hoặc nghiêng mặt bằng.** Chỉ bấm tại chỗ mới ra menu. Nodify giữ nút phải cho tới
  khi được báo là có menu riêng (`HasCustomContextMenu`).
- **Ô chữ có menu của Studio**, và thêm các dòng của hàng chứa nó, vì trong bảng của máy thì gần như chỗ nào cũng là ô chữ.
- **Nhân bản là lệnh của engine** (`CopyEndpoint`, `CopyScenario`), không phải nhiều lệnh thêm ghép lại ở cửa sổ. Cửa sổ có
  thể đang xem theo một khách hàng; ghép ở đó thì số riêng của khách ấy lọt vào bản chung, còn phần riêng của các khách
  khác thì mất. Link TCP của bản sao nhận cổng kế tiếp còn trống, tính cả cổng riêng của từng khách. Đổi tên một bản tin
  (`RenameMessage`) nằm ở engine cũng vì lý do này: bước nào, khách nào đang nhắc tới nó đều phải đổi theo.
- Agent không nhân bản được máy có link ra ngoài Studio, cũng như không tự tạo được một link như vậy.

**Một ô để tìm mọi thứ (Ctrl+K).** Càng nhiều thao tác nhanh thì càng khó nhớ chúng nằm ở đâu, nên có một chỗ biết hết.
Mỗi nguồn (`IFindSource`) trả về danh sách `Found`: chữ, loại, việc sẽ làm. Ô tìm không biết bên dưới là gì.

- **Thứ tự**: đúng tên, bắt đầu bằng chữ đã gõ, có đủ các từ trong tên, rồi mới tới loại và số (*102 event*), sau cùng là
  phần ghi thêm. Cùng hạng thì việc làm được ngay đứng trước. Chưa gõ gì thì năm việc vừa làm đứng đầu.
- **Chỉ có việc làm được lúc này.** Không giống menu, ở đây không hiện việc chưa làm được: người dùng đã gõ tên nó ra,
  gặp một dòng không bấm được thì chỉ mất thêm thời gian.
- **Ctrl+F tìm trong bản vẽ, F3 đi tiếp.** Tìm cả giá trị, CEID, tên máy trong từng bước. Kết quả theo thứ tự đọc: khung
  này xong tới khung dưới, trong khung thì từ trái sang phải.

**Phím tắt là dữ liệu** (`StudioKeys`). Bảng phím (phím `?`), chữ phím trong Ctrl+K và test cùng đọc một danh sách. Test so
nó với code của cửa sổ và với manual hai ngôn ngữ, nên không thể có phím chạy được mà không ai biết, hay phím ghi trong
tài liệu mà không chạy.

- Giữ phím mũi tên lâu bao nhiêu cũng là một lần Undo: `Nudge` chỉ dời trên bản vẽ, `EndNudge` mới ghi vào project khi thả
  phím hoặc khi bàn phím chuyển đi nơi khác.
- Cắt nhiều dây bằng một nhát (Alt+kéo) và đẩy chỗ (Shift+kéo) cũng vậy. Khung đang thu gọn thì hoặc đi cả, hoặc đứng yên,
  vì người dùng không thấy bước nào bên trong nằm ở phía nào của đường đẩy.

**Nghiệm thu: "Lot Start" vẽ được chỉ bằng kéo thả.** Một test đi từ project trống: thêm một máy, rồi kéo link, bản tin,
biến, event và lệnh vào bản vẽ, mỗi thứ thả lên bước trước nó. Nó chạy đạt và HOST nhận đúng mã lô, ở cả hai ngôn ngữ,
không lần nào phải nối dây hay chọn trong một ô. Chỉ còn số giây và lý do không đạt là phải viết. Làm test này mới thấy
hai chỗ còn thiếu:

- Không có gì để kéo ra bước **Kết nối**, bước mà kịch bản nào cũng bắt đầu bằng nó. Giờ kéo được một link.
- Kéo một event vào **Gắn report vào event** thì chỗ report vẫn trống. Giờ nó tự nhận những report mà kịch bản đã định
  nghĩa và có biến của event đó.


---

### 5.15 Kết quả Giai đoạn 10

**Mười hai panel, chỗ nào cũng đặt được.** Nắm tên panel để kéo: đặt cạnh nhau, chung một chỗ, hoặc tách ra cửa sổ
riêng cho màn hình thứ hai. Panel hai bên và phía dưới thu được vào cạnh cửa sổ, chỉ còn tên. Menu **Xem** mở lại
panel đã đóng, có ba bố cục làm sẵn, giữ bố cục riêng của người dùng, và đặt lại mặc định.

**Bố cục là một kiểu dữ liệu, không phải tệp của AvalonDock.** `Arrangement` là một cây: chia cột hoặc hàng, chỗ chứa
các panel, cửa sổ riêng. Nó nằm trong `Presentation` nên test chạy được không cần WPF. `Presentation.Docking` dựng cây
của AvalonDock từ đó rồi đọc ngược lại, và là project duy nhất biết tới AvalonDock. Có ba lợi ích:

- Bố cục đọc từ tệp được sửa lại trước khi dùng: panel lặp, panel thiếu, cửa sổ rỗng, kích thước vô lý. Tệp hỏng hẳn
  thì dùng bố cục mặc định, không báo lỗi. Panel của phiên bản sau này tự có chỗ, cạnh panel hàng xóm của nó.
- Panel đã đóng vẫn nằm trong bố cục, nên mở lại là về đúng chỗ cũ, kể cả sau khi khởi động lại.
- Bản vẽ và mặt bằng nhận phần cửa sổ rộng thêm, các danh sách bên cạnh giữ nguyên bề rộng.

**Cửa sổ tách ra vẫn là Studio.** Phím tắt, kéo thả từ đó vào bản vẽ, thả tệp vào đó đều chạy. Đóng cửa sổ chính thì
các cửa sổ này đóng theo. Màn hình hôm qua không còn thì cửa sổ về màn hình đang có.

**AvalonDock được vẽ lại toàn bộ** cho hợp với Studio: tên panel, nút, vạch chia, dấu thả. Khi thiếu chỗ thì chỉ tên dài
nhất bị rút ngắn, không phải mọi tên đều hẹp như nhau. Ba chỗ phải sửa hành vi của nó:

- Panel ở phía trên của cột trái bị thu lên cạnh trên của cửa sổ, vì AvalonDock chỉ hỏi nhóm gần nhất. Studio hỏi
  xem panel nằm phía nào của bản vẽ.
- Cửa sổ tách ra lần đầu có thể tràn khỏi màn hình. Studio chọn chỗ và cỡ cho nó.
- Đóng Studio thì cửa sổ riêng còn lại trên màn hình gần hai giây. Nay nó ẩn ngay.

**Chạy thử tìm ra một lỗi có từ Giai đoạn 8.** Mở lại Studio khi có panel ở cửa sổ riêng thì mọi dây trong bản vẽ biến
mất. Bản đồ nhỏ ở góc cũng dựng đủ các cổng của từng bước, và các cổng ẩn đó ghi vị trí 0 đè lên vị trí thật. Trước đây
thứ tự nạp may mắn che đi lỗi này. Nay bản đồ nhỏ chỉ vẽ ô màu, nên cũng nhẹ hơn.

**Tự kiểm tra** (`--self-check`) đi qua cả ba bố cục, tách, đóng, mở, gắn lại và thu một panel. Sau mỗi bước nó ghi bố
cục ra chữ, đọc lại, so hai bên, rồi xem mọi dây có biết chỗ của mình không.

**Còn thiếu.** Bố cục không điều khiển được qua MCP: nó là của người ngồi trước màn hình, không phải của project.

### 5.16 Kết quả Giai đoạn 11

**Số phiên bản nằm ở góc trên bên phải.** Có bản mới thì cạnh nó hiện một chấm xanh. Bấm vào là ra danh sách: bên
trái là các bản, bên phải là nội dung mới của bản đang chọn, vẽ ngay trong Studio, bôi đen và sao chép được. Nút
**Cập nhật** tải bộ cài, so mã, hỏi về những gì chưa lưu, cài, rồi Studio mở lại với đúng project đó.

**Hỏi ít và nói ít.** Studio hỏi GitHub nhiều nhất một lần mỗi ngày, tắt được, và chỉ hỏi danh sách phiên bản. Khi tự
hỏi mà không có mạng thì nó im lặng và thử lại sau một giờ. Khi người dùng hỏi thì nó nói rõ vì sao không có câu trả
lời. Đồng hồ máy bị chỉnh lùi cũng không làm nó im mãi.

**Chỉ chạy đúng tệp đã phát hành.** Ba lớp kiểm tra:

- Chỉ nhận tệp nằm trong phần release của repo này, qua HTTPS. Bản nháp, bản thử và tag của các package không được tính.
- Tệp tải về phải đúng dung lượng và đúng SHA-256 mà GitHub công bố, sai là xóa.
- Ngay trước khi chạy, tệp được khóa lại và so mã lần nữa, để không ai tráo được ở giữa.

Mã SHA-256 cho biết tệp không bị hỏng hay bị thay trên đường đi, chứ không cho biết ai làm ra nó. Muốn vậy phải có
chứng chỉ ký số, và Studio chưa có.

**Windows mở lại Studio, không phải Studio tự làm.** Bộ cài nhờ Windows đóng chương trình đang giữ tệp của nó, và mở
lại chương trình nào đã đăng ký. Studio đăng ký ngay trước khi cài, kèm đường dẫn của project.

**Ghi chú phát hành bằng hai ngôn ngữ.** Mỗi phiên bản có một tệp trong `release-notes`. Trong tệp, dòng
`<!-- en-US -->` và `<!-- vi-VN -->` chia phần theo ngôn ngữ: Studio chỉ hiện phần của người đọc, còn trang GitHub không
hiện hai dòng đó. Release tạo ra mà để trống phần mô tả thì workflow lấy tệp này điền vào.

**Phát hành.** Release có tag `app-vX.Y.Z` chạy `secsgemstudio-release.yml`: kiểm tra tag, phiên bản và ghi chú, chạy
test, làm bộ cài, thử cài, thử cập nhật, rồi gắn tệp vào chính release đó. Workflow NuGet nay chỉ chạy với tag bắt đầu
bằng `v`. Chạy tay workflow mới là diễn tập: làm đủ mọi việc trừ bước gắn tệp.

**Thử cập nhật trên Windows của CI.** `Test-Update.ps1` cài Studio, đóng vai GitHub ngay trên máy đó với một bản có số
cao hơn, bấm hai nút như người dùng, rồi xem ba việc: bộ cài đã chạy, tệp bị xóa đã có lại, Studio đã mở lại với
project cũ. Studio chỉ nhận địa chỉ thay cho GitHub khi địa chỉ đó nằm trên chính máy đang chạy.

**Còn thiếu.** Bản giải nén từ `.zip` không tự cập nhật, nút của nó mở trang tải. Studio không quay lại bản cũ hơn được:
muốn vậy phải tải bộ cài cũ từ trang của bản đó.

### 5.17 Kết quả Giai đoạn 12

**Một lần chạy nay là một ca sản xuất, không còn là một chuỗi bản tin.** Project khai báo nó làm ra gì: sản phẩm, mẫu
số lô, mẫu mã từng sản phẩm, số sản phẩm mỗi lô, lộ trình và kế hoạch. Mỗi công đoạn có các máy làm được nó, kịch bản
chạy với từng lô, kịch bản chuẩn bị máy, recipe, thời gian, tỉ lệ hỏng và vật tư. Mỗi sản phẩm là một tệp trong thư mục
`products`, sửa và hoàn tác được như mọi thứ khác.

**Kịch bản vẫn là sơ đồ người dùng vẽ, chỉ khác là chạy riêng cho từng lô trên từng máy.** `Line` giao cho máy rảnh lô
đã chờ lâu nhất, lô gấp đi trước, rồi chạy kịch bản của công đoạn đó với đúng máy đó. Mỗi lần chạy có biến riêng. Hai
điều làm cho một kịch bản dùng được cho mọi lô và mọi máy:

- Ô nào cũng nhận `{lot.id}`, `{unit.code}`, `{step.recipe}`… và thay bằng giá trị của lô đang nằm trên máy.
- Bước không ghi máy nào thì nói về **máy trên lộ trình**, tức là máy đang có lô.

**Lô bị lỗi thì bị giữ, các lô khác vẫn đi.** Người dùng hoặc agent cho nó đi tiếp, và nó làm lại đúng công đoạn đó. Máy mất
kết nối thì được chuẩn bị lại trước lô kế tiếp, kể cả khi link đã tự nối lại, nếu không nó sẽ nhận hết lô này tới lô khác rồi
giữ lại tất cả. Máy còn kết nối thì không chuẩn bị lại: nó vẫn nhớ report cũ và sẽ từ chối định nghĩa lần nữa.

**Đồng hồ chạy nhanh tới 1000 lần mà không timer nào hết giờ oan.** Đồng hồ nhảy tới timer gần nhất rồi dừng lại khi còn
ai đó có việc: bản tin đang đi, bên hỏi chưa đọc xong câu trả lời, một bước đang làm. Cách làm thử đầu tiên là chỉ cho thời
gian trôi nhanh hơn, và T3 hết giờ trong lúc đầu kia còn đang xử lý. Số đo với nhà máy thử bốn máy:

| Một ca tám giờ ở 1000× | |
| --- | --- |
| Thời gian thật | 33,5 giây |
| Số lô | 478, không lô nào bị giữ |
| Số dòng trace | 56.795 |
| Bộ nhớ của trace | 8 MB, và không tăng thêm: chỉ giữ 100.000 dòng mới nhất |

Bản kế hoạch nói phần cũ của trace nằm trong tệp tạm. Studio không làm vậy: phần cũ bị bỏ hẳn, còn lịch sử của 2000 lô đã
xong gần nhất vẫn có đủ trong panel **Lô hàng**. Chưa ai cần tới dòng trace của bảy giờ trước.

**Cùng số gieo thì cùng kết quả**: cùng các lô, cùng thời gian, cùng sản phẩm hỏng. Ngẫu nhiên không lấy từ một dãy số chung
mà tính từ số gieo, lô và bước, nên thứ tự chạy và máy nào nhận lô không làm đổi kết quả. Hai lô tới một máy đúng cùng lúc
thì vẫn có thể đổi thứ tự cho nhau.

**Trên màn hình.** Trang **Sản xuất** khai báo sản phẩm, lộ trình, kế hoạch. Panel **Lô hàng** cho mỗi lô một dòng, và bên
dưới là những gì người ta vẫn tra trong MES: đã qua máy nào, lúc nào, vật tư nào, từng sản phẩm với mã Data Matrix hoặc QR
và lý do hỏng. Một lô là một lô ở mọi chỗ: chọn nó trong panel thì nó sáng trên mặt bằng, bản vẽ hiện các bước của nó, trace
lọc theo nó được. Khi không ai chọn, bản vẽ theo một lô cho tới khi xong mới sang lô khác, vì nhảy qua lại giữa mười lô thì
không ai nhìn kịp.

**Xem chạy thật mới thấy, test trước đó không thấy:**

- Kế hoạch của project mới gõ vào mà không được lưu: trang chỉ nghe kế hoạch sau lần sửa đầu tiên.
- Máy làm việc ngắn hơn thời gian bản tin chạy trên mặt bằng thì trông như đứng yên. Nay việc đó hiện ít nhất một rưỡi
  giây, và những gì tới sau chờ nó.
- Sản phẩm bị ghi là hỏng ngay khi lô vừa tới máy, trước khi có ai kiểm tra.
- Trong cửa sổ không có chỗ nào để nói "máy trên lộ trình", dù agent làm được. Viết manual mới lộ ra.

**Còn thiếu.** Với khách hàng dùng số event khác, bước dành cho máy trên lộ trình vẫn giữ số của bản chung, vì số của khách
gắn với từng máy. Studio cảnh báo, và sửa được ở bước đó cho riêng khách.

### 5.18 Kết quả Giai đoạn 13

**Trang đầu nay có ba nhà máy làm việc không ngừng, cạnh ba bài học ngắn.** Mỗi nhà máy để thấy một điều khác nhau:

| Nhà máy | Có gì | Để thấy điều gì |
| --- | --- | --- |
| Đóng gói chip | 11 máy, 2 sản phẩm, 9 công đoạn từ mài lưng tới test cuối | Từng chip có mã và vào bin; dây hàn bị đứt; rút cáp thì lô bị giữ; nút thắt nằm ở đâu |
| Một góc nhà máy wafer | 8 máy, 2 lớp, lô quay lại máy cũ | Hàng chờ trước máy quang khắc; lô gấp; một số đo giữ lô lại |
| Dây chuyền SMT | 7 máy, 2 loại bo | Từ một cuộn linh kiện lỗi tìm ra các bo đã dùng nó; cả ca trong chừng một phút |

Cả ba chỉ dùng GEM cơ bản và là bản rút gọn. Hướng dẫn nói rõ điều đó ngay ở bước đầu: lô thật có hàng nghìn chip, chip
thật có hàng chục lớp, và nhiều máy SMT thật không nói SECS/GEM.

**Nhiều máy chỉ cần rất ít kịch bản.** Một kịch bản chuẩn bị máy và một kịch bản chạy lô dùng chung cho hầu hết máy, vì các
bước đều dành cho máy trên lộ trình. Chỉ máy nào làm việc khác mới có kịch bản riêng: máy hàn dây, máy khắc mã, máy test, máy
đo. `FactoryParts` giữ phần chung, nên thêm một nhà máy mẫu là thêm một tệp.

**Số gieo và nhịp vào được chọn bằng cách đo, không đoán.** Hướng dẫn bảo người mới chờ một việc thì việc đó phải xảy ra sớm, và
lô bị giữ khi được cho đi tiếp thì phải về tới đích:

| | Đóng gói chip | Wafer | SMT |
| --- | --- | --- | --- |
| Hai lô cách nhau | 330 giây | 600 giây | 360 giây |
| Một ca ở 1000× | 87 lô, 8,6 giờ trong 78 giây | 48 lô, 8,8 giờ trong 64 giây | 80 lô, 8,5 giờ trong 59 giây |
| Sản phẩm đạt | 94,1 % | 99,7 % | 93,8 % |
| Việc đáng xem | Mười một lần đứt dây, lần đầu ở phút 13 | Ba lô bị giữ: 52,7 nm, giới hạn 48, lần đầu ở phút 25 | |
| Máy bận nhất | DIE-01, 82 %; ở nhịp 200 giây thì 4 lô chờ nó | LITHO-01, 84 %, có lúc 3 lô chờ | REFLOW-01, 87 % |

**Hướng dẫn của nhà máy cũng tự biết khi nào xong**: đã chọn một lô chưa, trace đã lọc theo lô chưa, lô bị giữ đã đi tiếp chưa,
hàng chờ đã dài ra chưa. Test làm theo từng chữ của cả ba hướng dẫn, bằng cả hai ngôn ngữ, với dây chuyền chạy thật.

**Xem chạy thật mới thấy:**

- Mở project khác thì dây chuyền cũ vẫn chạy ngầm, và cửa sổ vẫn hiện kết quả của nó. Nay nó dừng hẳn, kể cả khi một agent vừa
  cho nó chạy và cửa sổ chưa kịp biết.
- Mười một máy đứng gần nhau thì thẻ máy này đè lên thẻ máy kia. Nay thẻ dài hay ngắn tùy khoảng trống giữa hai máy; máy đang chọn
  hoặc đang trỏ tới luôn có thẻ đầy đủ.
- Linktest của mười một link phủ kín mặt bằng và trace. Khi chạy dây chuyền, mặt bằng không ghi tên chúng nữa, và trace giấu
  chúng cho tới khi có người bật lại.
- Project mở ra ở kịch bản đứng đầu theo bảng chữ cái, tức là "Test cuối". Nay là kịch bản mà một lô gặp đầu tiên.
- Tìm theo mã cuộn vật tư hoặc mã của một sản phẩm thì không ra gì. Nay ra đúng lô.

**Chạy đi chạy lại nhiều lần mới lộ ra ba lỗi của giai đoạn trước:**

- Máy tính bận vài phần nghìn giây thì cả bảy link của dây chuyền SMT rớt cùng lúc. Đồng hồ nhanh chỉ chậm lại tới khi câu trả
  lời được *gửi*, mà bên hỏi còn phải đọc nó; ở 1000 lần thì 5 ms thật đã là T6. Nay nó chậm tới khi bên hỏi cất đồng hồ chờ
  đi (`LinkClock`).
- Link rớt rồi tự nối lại thì không ai để ý, còn máy đã quên hết report: từ đó mọi lô đều bị giữ. Nay dây chuyền nhớ máy được
  chuẩn bị trên kết nối thứ mấy, và chuẩn bị lại khi con số đó đổi.
- Cùng số gieo mà dây hàn đứt ở những lô khác nhau, tùy máy nào trong ba máy rảnh trước. Nay máy không dự phần vào may rủi của
  lô.

**Còn thiếu.** Chưa có carrier, process job hay bản đồ wafer: thư viện có sẵn, Studio chưa có bước nào cho chúng. Các máy trong
một nhà máy mẫu dùng chung số event, máy thật thì hiếm khi vậy.

## 6. Các quyết định

| # | Câu hỏi | Đã chọn |
| --- | --- | --- |
| Q1 | Mã nguồn đặt ở đâu? | Trong repo `Barbatos.SecsGem`, thư mục `apps/` |
| Q2 | Control vẽ graph? | **Nodify** 7.3.0, giấy phép MIT. Chỉ `Presentation.Graph` biết đến nó |
| Q3 | Lấy `Barbatos.SecsGem` từ đâu? | `ProjectReference` thẳng vào các project trong `src/` |
| Q4 | MCP server nằm ở đâu? | **Trong Studio** |
| Q5 | Bắt đầu Giai đoạn 1? | Có. Giai đoạn 1 và 2 không phụ thuộc vào số FPS. Giai đoạn 4 đã làm mà chưa có số đó, xem 5.8 |
| Q6 | Nếu máy văn phòng không đạt 60 FPS? | Vẽ gói tin bằng lớp 2D phủ lên; cảnh vẫn là `Viewport3D` |
| Q7 | Vòng 2: bố cục panel? | **AvalonDock** 5.1.0, giấy phép Ms-PL, kèm giấy phép của nó trong bộ cài |
| Q8 | Vòng 2: mã QR và Data Matrix? | **ZXing.Net** 0.16.11, giấy phép Apache-2.0. Vừa vẽ vừa đọc được |
| Q9 | Vòng 2: phát hành Studio thế nào? | GitHub Release trong repo này, tag `app-vX.Y.Z`. Tag và release do chủ dự án tạo |
| Q10 | Vòng 2: video trong hướng dẫn? | Không. Bàn tay mẫu tự diễn lại thao tác: luôn đúng với bản đang dùng, bằng cả hai ngôn ngữ |
| Q11 | Vòng 2: dây chuyền mẫu nào trước? | Đóng gói chip |

---

### Nguồn tham khảo ngoài repo

- [Maximize WPF 3D
  Performance](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/graphics-multimedia/maximize-wpf-3d-performance)
- [Graphics Rendering
  Tiers](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/graphics-rendering-tiers)
- [Nodify](https://github.com/miroiu/nodify)
- [AvalonDock](https://github.com/Dirkster99/AvalonDock), [ZXing.Net](https://github.com/micjahn/ZXing.Net)
- [Semiconductor Back-End Process, Episode 6 - SK
  hynix](https://news.skhynix.com/semiconductor-back-end-process-episode-6-conventional-packages/)
- [6 crucial steps in semiconductor manufacturing -
  ASML](https://www.asml.com/en/news/stories/2021/semiconductor-manufacturing-process-steps)
- [Simulation analysis of semiconductor manufacturing with small lot size, WSC
  2008](https://www.informs-sim.org/wsc08papers/262.pdf)
- [Advanced MES Capabilities for
  Semiconductor](https://www.criticalmanufacturing.com/wp-content/uploads/2024/09/Advanced-MES-Capabilities-for-Semiconductor.pdf)
- [Highlighting guide, Tutorial Framework -
  Unity](https://docs.unity3d.com/Packages/com.unity.learn.iet-framework@5.0/manual/highlight-guide.html)
- [Releases now expose digests for release
  assets](https://github.blog/changelog/2025-06-03-releases-now-expose-digests-for-release-assets/)
