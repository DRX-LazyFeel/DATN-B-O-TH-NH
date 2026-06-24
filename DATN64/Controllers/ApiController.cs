using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using DATN64.Models;
using DATN64.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DATN64.Controllers
{
    [Route("api/[action]")]
    [ApiController]
    public class ApiController : ControllerBase
    {
        // 1. AUTHENTICATION & SESSION
        [HttpPost]
        public IActionResult Login([FromBody] LoginRequest req)
        {
            if (req == null || string.IsNullOrEmpty(req.Email) || string.IsNullOrEmpty(req.Password))
            {
                return BadRequest(new { message = "Email và mật khẩu không được trống." });
            }

            // Check Employee Login
            var emp = MockDataService.Instance.Employees
                .FirstOrDefault(e => e.Email.Equals(req.Email, StringComparison.OrdinalIgnoreCase) && e.Password == req.Password);

            if (emp != null)
            {
                if (emp.Status != "Đang làm việc")
                {
                    return BadRequest(new { message = "Tài khoản của bạn đang bị khóa hoặc tạm ngưng hoạt động." });
                }

                var userRoles = emp.Roles;
                var allPermissions = new List<string>();
                foreach (var r in userRoles)
                {
                    var rPermObj = MockDataService.Instance.RolesList.FirstOrDefault(rp => rp.RoleName == r);
                    if (rPermObj != null)
                    {
                        allPermissions.AddRange(rPermObj.Permissions);
                    }
                }

                var permissions = allPermissions.Distinct().ToList();
                
                HttpContext.Session.SetString("UserEmail", emp.Email);
                HttpContext.Session.SetString("UserName", emp.FullName);
                HttpContext.Session.SetString("UserRoles", string.Join(",", userRoles));
                HttpContext.Session.SetString("UserPermissions", string.Join(",", permissions));

                return Ok(new MockDataService.UserSession
                {
                    FullName = emp.FullName,
                    Email = emp.Email,
                    Roles = userRoles,
                    Permissions = permissions,
                    Avatar = emp.FullName.Substring(0, 1).ToUpper()
                });
            }

            // Check Customer Login
            if (req.Email.Equals("customer@gmail.com", StringComparison.OrdinalIgnoreCase) && req.Password == "123")
            {
                HttpContext.Session.SetString("UserEmail", "customer@gmail.com");
                HttpContext.Session.SetString("UserName", "Khách Hàng Demo");
                HttpContext.Session.SetString("UserRoles", "Khách hàng");
                HttpContext.Session.SetString("UserPermissions", "");

                return Ok(new MockDataService.UserSession
                {
                    FullName = "Khách Hàng Demo",
                    Email = "customer@gmail.com",
                    Roles = new List<string> { "Khách hàng" },
                    Permissions = new List<string>(),
                    Avatar = "K"
                });
            }

            return BadRequest(new { message = "Tài khoản hoặc mật khẩu không chính xác." });
        }

        [HttpPost]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return Ok(new { message = "Đã đăng xuất thành công." });
        }

        [HttpGet]
        public IActionResult GetSession()
        {
            var email = HttpContext.Session.GetString("UserEmail");
            if (string.IsNullOrEmpty(email))
            {
                return Unauthorized(new { message = "Chưa đăng nhập phiên làm việc." });
            }

            var name = HttpContext.Session.GetString("UserName") ?? "Khách";
            var rolesStr = HttpContext.Session.GetString("UserRoles") ?? "";
            var roles = rolesStr.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            var permsStr = HttpContext.Session.GetString("UserPermissions") ?? "";
            var perms = permsStr.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

            return Ok(new MockDataService.UserSession
            {
                FullName = name,
                Email = email,
                Roles = roles,
                Permissions = perms,
                Avatar = name.Substring(0, 1).ToUpper()
            });
        }

        [HttpPost]
        public IActionResult ChangePassword([FromBody] ChangePasswordRequest req)
        {
            var email = HttpContext.Session.GetString("UserEmail");
            if (string.IsNullOrEmpty(email)) return Unauthorized();

            var emp = MockDataService.Instance.Employees.FirstOrDefault(e => e.Email == email);
            if (emp != null)
            {
                if (emp.Password != req.OldPassword)
                {
                    return BadRequest(new { message = "Mật khẩu cũ không chính xác." });
                }
                emp.Password = req.NewPassword;
                return Ok(new { message = "Đổi mật khẩu thành công!" });
            }

            return BadRequest(new { message = "Không thể đổi mật khẩu cho tài khoản này." });
        }

        [HttpGet]
        public IActionResult Profile()
        {
            var email = HttpContext.Session.GetString("UserEmail");
            if (string.IsNullOrEmpty(email)) return Unauthorized();

            var emp = MockDataService.Instance.Employees.FirstOrDefault(e => e.Email == email);
            if (emp == null)
            {
                return Ok(new
                {
                    fullName = HttpContext.Session.GetString("UserName"),
                    email = email,
                    phone = "0900000000",
                    roles = new List<string> { "Khách hàng" }
                });
            }

            return Ok(new
            {
                fullName = emp.FullName,
                email = emp.Email,
                phone = emp.Phone,
                roles = emp.Roles,
                joinedDate = emp.JoinedDate
            });
        }

        // 2. DASHBOARD
        [HttpGet]
        public IActionResult GetDashboard()
        {
            var completedOrders = MockDataService.Instance.Orders.Where(o => o.Status == "Hoàn thành").ToList();
            decimal totalRevenue = completedOrders.Sum(o => o.Total);
            int totalOrders = MockDataService.Instance.Orders.Count;
            int pendingOrders = MockDataService.Instance.Orders.Count(o => o.Status == "Đơn mới" || o.Status == "Đã xác nhận");
            int totalProducts = MockDataService.Instance.Products.Count;
            var lowStockProducts = MockDataService.Instance.Products.Where(p => p.Stock <= 3).ToList();
            var recentNotifications = MockDataService.Instance.Notifications.OrderByDescending(n => n.Timestamp).Take(5).ToList();
            var topProducts = MockDataService.Instance.Products.Where(p => p.IsBestSeller).ToList();

            return Ok(new
            {
                totalRevenue,
                totalOrders,
                pendingOrders,
                totalProducts,
                lowStockProducts,
                recentNotifications,
                topProducts,
                customers = MockDataService.Instance.Customers.ToList()
            });
        }

        // 3. PRODUCTS
        [HttpGet]
        public IActionResult GetProducts(string? search, string? category, string? brand)
        {
            var products = MockDataService.Instance.Products.AsQueryable();

            if (!string.IsNullOrEmpty(search))
            {
                products = products.Where(p => p.Name.Contains(search, StringComparison.OrdinalIgnoreCase) || p.SKU.Contains(search, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrEmpty(category))
            {
                products = products.Where(p => p.Category == category);
            }
            if (!string.IsNullOrEmpty(brand))
            {
                products = products.Where(p => p.Brand == brand);
            }

            return Ok(products.ToList());
        }

        [HttpPost]
        public IActionResult CreateProduct([FromBody] MockDataService.Product p)
        {
            p.Id = MockDataService.Instance.Products.Any() ? MockDataService.Instance.Products.Max(prod => prod.Id) + 1 : 1;
            p.Image = string.IsNullOrEmpty(p.Image) ? "https://images.unsplash.com/photo-1531297484001-80022131f5a1?q=80&w=300" : p.Image;
            p.Images = new List<string> { p.Image };
            p.OriginalPrice = p.Price;
            MockDataService.Instance.Products.Add(p);
            return Ok(new { message = "Thêm sản phẩm thành công!", product = p });
        }

        [HttpPost]
        public IActionResult EditProduct([FromBody] MockDataService.Product p)
        {
            var target = MockDataService.Instance.Products.FirstOrDefault(prod => prod.Id == p.Id);
            if (target == null) return NotFound(new { message = "Không tìm thấy sản phẩm." });

            target.Name = p.Name;
            target.SKU = p.SKU;
            target.Barcode = p.Barcode;
            target.Brand = p.Brand;
            target.Category = p.Category;
            target.Supplier = p.Supplier;
            target.ImportPrice = p.ImportPrice;
            target.Price = p.Price;
            target.Stock = p.Stock;
            target.Specifications = p.Specifications;
            target.Status = p.Status;
            if (!string.IsNullOrEmpty(p.Image))
            {
                target.Image = p.Image;
            }
            return Ok(new { message = "Cập nhật sản phẩm thành công!", product = target });
        }

        [HttpPost]
        public IActionResult DeleteProduct([FromBody] DeleteRequest req)
        {
            var target = MockDataService.Instance.Products.FirstOrDefault(p => p.Id == req.Id);
            if (target == null) return NotFound(new { message = "Không tìm thấy sản phẩm." });

            MockDataService.Instance.Products.Remove(target);
            return Ok(new { message = "Đã xóa sản phẩm thành công." });
        }

        [HttpPost]
        public IActionResult UpdateDiscount([FromBody] UpdateDiscountRequest req)
        {
            var target = MockDataService.Instance.Products.FirstOrDefault(prod => prod.Id == req.Id);
            if (target == null) return NotFound(new { message = "Không tìm thấy sản phẩm." });

            if (req.DiscountPrice > 0 && req.Hours > 0)
            {
                if (target.OriginalPrice == 0)
                {
                    target.OriginalPrice = target.Price;
                }
                target.Price = req.DiscountPrice;
                target.DiscountExpiry = DateTime.Now.AddHours(req.Hours);
                target.DiscountRate = (int)Math.Round((1 - (req.DiscountPrice / target.OriginalPrice)) * 100);
            }
            else
            {
                if (target.OriginalPrice > 0)
                {
                    target.Price = target.OriginalPrice;
                    target.OriginalPrice = 0;
                }
                target.DiscountExpiry = null;
                target.DiscountRate = 0;
            }

            return Ok(new { message = "Cập nhật giảm giá thành công!", product = target });
        }

        // 4. CATEGORIES, BRANDS, SUPPLIERS
        [HttpGet]
        public IActionResult GetCategories() => Ok(MockDataService.Instance.Categories.ToList());

        [HttpPost]
        public IActionResult CreateCategory([FromBody] MockDataService.Category c)
        {
            c.Id = MockDataService.Instance.Categories.Any() ? MockDataService.Instance.Categories.Max(cat => cat.Id) + 1 : 1;
            MockDataService.Instance.Categories.Add(c);
            return Ok(new { message = "Thêm danh mục thành công!", category = c });
        }

        [HttpGet]
        public IActionResult GetBrands() => Ok(MockDataService.Instance.Brands.ToList());

        [HttpPost]
        public IActionResult CreateBrand([FromBody] MockDataService.Brand b)
        {
            b.Id = MockDataService.Instance.Brands.Any() ? MockDataService.Instance.Brands.Max(br => br.Id) + 1 : 1;
            MockDataService.Instance.Brands.Add(b);
            return Ok(new { message = "Thêm thương hiệu thành công!", brand = b });
        }

        [HttpGet]
        public IActionResult GetSuppliers() => Ok(MockDataService.Instance.Suppliers.ToList());

        [HttpPost]
        public IActionResult CreateSupplier([FromBody] MockDataService.Supplier s)
        {
            s.Id = MockDataService.Instance.Suppliers.Any() ? MockDataService.Instance.Suppliers.Max(sup => sup.Id) + 1 : 1;
            MockDataService.Instance.Suppliers.Add(s);
            return Ok(new { message = "Thêm nhà cung cấp thành công!", supplier = s });
        }

        // 5. INVENTORY & STOCK TRANSACTIONS
        [HttpGet]
        public IActionResult GetInventoryTransactions() => Ok(MockDataService.Instance.InventoryTransactions.OrderByDescending(t => t.Date).ToList());

        [HttpPost]
        public IActionResult ImportStock([FromBody] StockAdjustRequest req)
        {
            var p = MockDataService.Instance.Products.FirstOrDefault(prod => prod.SKU == req.ProductSKU);
            if (p == null) return NotFound(new { message = "Không tìm thấy sản phẩm có SKU tương ứng." });

            p.Stock += req.Quantity;
            
            var trans = new MockDataService.InventoryTransaction
            {
                Id = MockDataService.Instance.InventoryTransactions.Any() ? MockDataService.Instance.InventoryTransactions.Max(t => t.Id) + 1 : 1,
                Code = "GRN-" + DateTime.Now.ToString("yyMMddHHmmss"),
                Type = "Nhập kho",
                ProductSKU = req.ProductSKU,
                ProductName = p.Name,
                QuantityChange = req.Quantity,
                Creator = HttpContext.Session.GetString("UserName") ?? "Hệ thống",
                Date = DateTime.Now,
                Note = req.Note
            };
            MockDataService.Instance.InventoryTransactions.Add(trans);

            return Ok(new { message = "Nhập kho thành công!", product = p, transaction = trans });
        }

        [HttpPost]
        public IActionResult ExportStock([FromBody] StockAdjustRequest req)
        {
            var p = MockDataService.Instance.Products.FirstOrDefault(prod => prod.SKU == req.ProductSKU);
            if (p == null) return NotFound(new { message = "Không tìm thấy sản phẩm có SKU tương ứng." });
            if (p.Stock < req.Quantity) return BadRequest(new { message = "Tồn kho không đủ để xuất!" });

            p.Stock -= req.Quantity;
            
            var trans = new MockDataService.InventoryTransaction
            {
                Id = MockDataService.Instance.InventoryTransactions.Any() ? MockDataService.Instance.InventoryTransactions.Max(t => t.Id) + 1 : 1,
                Code = "GIN-" + DateTime.Now.ToString("yyMMddHHmmss"),
                Type = "Xuất kho",
                ProductSKU = req.ProductSKU,
                ProductName = p.Name,
                QuantityChange = -req.Quantity,
                Creator = HttpContext.Session.GetString("UserName") ?? "Hệ thống",
                Date = DateTime.Now,
                Note = req.Note
            };
            MockDataService.Instance.InventoryTransactions.Add(trans);

            return Ok(new { message = "Xuất kho thành công!", product = p, transaction = trans });
        }

        // 6. ORDERS & POS
        [HttpGet]
        public IActionResult GetOrders() => Ok(MockDataService.Instance.Orders.OrderByDescending(o => o.OrderDate).ToList());

        [HttpGet]
        public IActionResult GetOrderDetail(int id)
        {
            var order = MockDataService.Instance.Orders.FirstOrDefault(o => o.Id == id);
            if (order == null) return NotFound();
            return Ok(order);
        }

        [HttpPost]
        public IActionResult CreateOrderPOS([FromBody] POSOrderRequest req)
        {
            if (req.ProductIds == null || req.ProductIds.Count == 0)
            {
                return BadRequest(new { message = "Giỏ hàng rỗng." });
            }

            var orderItems = new List<MockDataService.OrderItem>();
            for (int i = 0; i < req.ProductIds.Count; i++)
            {
                var pid = req.ProductIds[i];
                var qty = req.Quantities[i];

                var prod = MockDataService.Instance.Products.FirstOrDefault(p => p.Id == pid);
                if (prod != null)
                {
                    if (prod.Stock < qty)
                    {
                        return BadRequest(new { message = $"Sản phẩm '{prod.Name}' không đủ tồn kho (chỉ còn {prod.Stock})." });
                    }
                    prod.Stock -= qty; // Deduct stock

                    orderItems.Add(new MockDataService.OrderItem
                    {
                        ProductId = prod.Id,
                        ProductName = prod.Name,
                        SKU = prod.SKU,
                        Image = prod.Image,
                        Quantity = qty,
                        Price = prod.Price
                    });
                }
            }

            var newOrder = new MockDataService.Order
            {
                Id = MockDataService.Instance.Orders.Any() ? MockDataService.Instance.Orders.Max(o => o.Id) + 1 : 1,
                OrderCode = "ORD-" + DateTime.Now.ToString("yyMMdd") + (MockDataService.Instance.Orders.Count + 1).ToString("D3"),
                CustomerName = string.IsNullOrEmpty(req.CustomerName) ? "Khách Hàng Vãng Lai" : req.CustomerName,
                CustomerPhone = req.CustomerPhone ?? "",
                CustomerAddress = "Mua trực tiếp tại cửa hàng",
                OrderDate = DateTime.Now,
                Status = "Hoàn thành",
                Channel = "Cửa hàng",
                PaymentMethod = req.PaymentMethod ?? "Tiền mặt",
                Items = orderItems
            };

            MockDataService.Instance.Orders.Add(newOrder);

            // Add notification
            MockDataService.Instance.Notifications.Add(new MockDataService.SystemNotification
            {
                Id = MockDataService.Instance.Notifications.Any() ? MockDataService.Instance.Notifications.Max(n => n.Id) + 1 : 1,
                Title = "Đơn hàng POS mới",
                Message = $"Đơn hàng {newOrder.OrderCode} vừa thanh toán thành công {newOrder.Total:N0} đ.",
                Type = "Đơn mới",
                Timestamp = DateTime.Now,
                IsRead = false
            });

            return Ok(new { message = "Đơn hàng POS đã được xác nhận & in hóa đơn thành công!", order = newOrder });
        }

        [HttpPost]
        public IActionResult CreateOrderOnline([FromBody] OnlineOrderRequest req)
        {
            if (req.Items == null || !req.Items.Any()) return BadRequest(new { message = "Giỏ hàng rỗng." });

            var orderItems = new List<MockDataService.OrderItem>();
            foreach (var item in req.Items)
            {
                var prod = MockDataService.Instance.Products.FirstOrDefault(p => p.Id == item.ProductId);
                if (prod != null)
                {
                    if (prod.Stock < item.Quantity)
                    {
                        return BadRequest(new { message = $"Sản phẩm {prod.Name} không đủ hàng." });
                    }
                    prod.Stock -= item.Quantity;
                    orderItems.Add(new MockDataService.OrderItem
                    {
                        ProductId = prod.Id,
                        ProductName = prod.Name,
                        SKU = prod.SKU,
                        Image = prod.Image,
                        Quantity = item.Quantity,
                        Price = prod.Price
                    });
                }
            }

            var newOrder = new MockDataService.Order
            {
                Id = MockDataService.Instance.Orders.Any() ? MockDataService.Instance.Orders.Max(o => o.Id) + 1 : 1,
                OrderCode = "ORD-ONL-" + DateTime.Now.ToString("yyMMddHHmmss"),
                CustomerName = req.CustomerName,
                CustomerPhone = req.CustomerPhone,
                CustomerAddress = req.CustomerAddress,
                OrderDate = DateTime.Now,
                Status = "Đơn mới",
                Channel = "Website",
                PaymentMethod = req.PaymentMethod,
                Items = orderItems,
                Discount = req.Discount,
                VoucherCode = req.VoucherCode ?? "",
                Note = req.Note ?? ""
            };

            MockDataService.Instance.Orders.Add(newOrder);

            // Deduct voucher quantity if valid
            if (!string.IsNullOrEmpty(req.VoucherCode))
            {
                var voucher = MockDataService.Instance.Vouchers.FirstOrDefault(v => v.Code.Equals(req.VoucherCode, StringComparison.OrdinalIgnoreCase));
                if (voucher != null && voucher.Quantity > 0)
                {
                    voucher.Quantity--;
                }
            }

            MockDataService.Instance.Notifications.Add(new MockDataService.SystemNotification
            {
                Id = MockDataService.Instance.Notifications.Any() ? MockDataService.Instance.Notifications.Max(n => n.Id) + 1 : 1,
                Title = "Đơn Online mới",
                Message = $"Đơn hàng trực tuyến {newOrder.OrderCode} vừa đặt hàng thành công.",
                Type = "Đơn mới",
                Timestamp = DateTime.Now,
                IsRead = false
            });

            return Ok(new { message = "Đặt hàng trực tuyến thành công!", order = newOrder });
        }

        [HttpPost]
        public IActionResult UpdateOrderStatus([FromBody] UpdateOrderStatusRequest req)
        {
            var target = MockDataService.Instance.Orders.FirstOrDefault(o => o.Id == req.Id);
            if (target == null) return NotFound(new { message = "Không tìm thấy đơn hàng." });

            target.Status = req.Status;
            return Ok(new { message = "Cập nhật trạng thái đơn hàng thành công!", order = target });
        }

        // 7. CUSTOMERS
        [HttpGet]
        public IActionResult GetCustomers() => Ok(MockDataService.Instance.Customers.ToList());

        [HttpPost]
        public IActionResult CreateCustomer([FromBody] MockDataService.Customer c)
        {
            c.Id = MockDataService.Instance.Customers.Any() ? MockDataService.Instance.Customers.Max(cust => cust.Id) + 1 : 1;
            c.CreatedDate = DateTime.Now;
            c.Points = 0;
            c.MembershipRank = "Đồng";
            MockDataService.Instance.Customers.Add(c);
            return Ok(new { message = "Thêm khách hàng thành công!", customer = c });
        }

        // 8. PROMOTIONS
        [HttpGet]
        public IActionResult GetPromotions() => Ok(MockDataService.Instance.Vouchers.ToList());

        [HttpPost]
        public IActionResult CreateVoucher([FromBody] MockDataService.Voucher v)
        {
            v.Id = MockDataService.Instance.Vouchers.Any() ? MockDataService.Instance.Vouchers.Max(voc => voc.Id) + 1 : 1;
            v.Status = "Đang diễn ra";
            MockDataService.Instance.Vouchers.Add(v);
            return Ok(new { message = "Tạo mã khuyến mãi thành công!", voucher = v });
        }

        [HttpGet]
        public IActionResult GetVouchers()
        {
            var vouchers = MockDataService.Instance.Vouchers.Where(v => v.Status == "Đang diễn ra" && v.EndDate > DateTime.Now).ToList();
            return Ok(vouchers);
        }

        [HttpPost]
        public IActionResult ApplyVoucher([FromBody] ApiApplyVoucherRequest req)
        {
            var voucher = MockDataService.Instance.Vouchers.FirstOrDefault(v => 
                v.Code.Equals(req.Code, StringComparison.OrdinalIgnoreCase) && 
                v.Status == "Đang diễn ra" && 
                v.EndDate > DateTime.Now && 
                v.StartDate <= DateTime.Now);

            if (voucher == null)
            {
                return BadRequest(new { message = "Mã giảm giá không tồn tại hoặc đã hết hạn!" });
            }

            if (req.CartItems == null || !req.CartItems.Any())
            {
                return BadRequest(new { message = "Giỏ hàng rỗng." });
            }

            decimal subtotal = 0;
            decimal eligibleSubtotal = 0;

            foreach (var item in req.CartItems)
            {
                var prod = MockDataService.Instance.Products.FirstOrDefault(p => p.Id == item.ProductId);
                if (prod != null)
                {
                    decimal price = prod.Price;
                    decimal itemTotal = price * item.Quantity;
                    subtotal += itemTotal;

                    bool isCurrentlyDiscounted = prod.DiscountExpiry.HasValue && prod.DiscountExpiry.Value > DateTime.Now;
                    if (!isCurrentlyDiscounted)
                    {
                        eligibleSubtotal += itemTotal;
                    }
                }
            }

            if (subtotal < voucher.MinOrderValue)
            {
                return BadRequest(new { message = $"Đơn hàng tối thiểu phải đạt {voucher.MinOrderValue:N0} đ để dùng mã này!" });
            }

            if (eligibleSubtotal == 0)
            {
                return Ok(new { 
                    success = true, 
                    discount = 0m, 
                    message = "Mã hợp lệ, nhưng số tiền giảm là 0 đ vì tất cả sản phẩm trong giỏ hàng đều đang được giảm giá Flash Sale!" 
                });
            }

            decimal discount = 0;
            if (voucher.Type == "Giảm %")
            {
                discount = eligibleSubtotal * (voucher.Value / 100m);
            }
            else if (voucher.Type == "Giảm tiền")
            {
                discount = Math.Min(voucher.Value, eligibleSubtotal);
            }

            return Ok(new { 
                success = true, 
                discount = discount, 
                message = $"Áp dụng mã thành công! Đã giảm giá trên các sản phẩm không khuyến mãi (Tổng tiền xét giảm: {eligibleSubtotal:N0} đ)" 
            });
        }

        // 9. TIKTOK SHOP
        [HttpGet]
        public IActionResult GetTiktokConfig() => Ok(MockDataService.Instance.TikTokConfig);

        [HttpPost]
        public IActionResult SaveTiktokConfig([FromBody] MockDataService.TikTokShopConfig cfg)
        {
            var current = MockDataService.Instance.TikTokConfig;
            current.IsConnected = cfg.IsConnected;
            current.ShopName = cfg.ShopName;
            current.ShopId = cfg.ShopId;
            current.SyncStatus = cfg.IsConnected ? "Bình thường" : "Chưa kết nối";
            current.LastSyncTime = DateTime.Now;

            return Ok(new { message = "Lưu cấu hình TikTok Shop thành công!", config = current });
        }

        [HttpPost]
        public IActionResult SyncTiktok([FromBody] SyncTiktokRequest? req)
        {
            var current = MockDataService.Instance.TikTokConfig;
            if (!current.IsConnected) return BadRequest(new { message = "Vui lòng kết nối TikTok Shop trước!" });

            current.LastSyncTime = DateTime.Now;
            string syncType = (req != null && !string.IsNullOrEmpty(req.SyncType)) ? req.SyncType : "Sản phẩm";
            string msg = "";
            if (syncType == "Sản phẩm")
            {
                msg = $"Đồng bộ thành công {MockDataService.Instance.Products.Count} sản phẩm lên TikTok Shop.";
            }
            else if (syncType == "Đơn hàng")
            {
                msg = "Đồng bộ thành công đơn hàng mới từ TikTok Shop.";
            }
            else // Tồn kho
            {
                msg = "Cập nhật tồn kho sản phẩm thành công lên TikTok Shop.";
            }

            var log1 = new MockDataService.TikTokSyncLog
            {
                Id = MockDataService.Instance.TikTokSyncLogs.Any() ? MockDataService.Instance.TikTokSyncLogs.Max(l => l.Id) + 1 : 1,
                Type = syncType,
                Message = msg,
                Status = "Thành công",
                Timestamp = DateTime.Now
            };
            MockDataService.Instance.TikTokSyncLogs.Add(log1);

            return Ok(new { message = $"Yêu cầu đồng bộ {syncType} hoàn tất!", lastSyncTime = current.LastSyncTime, log = log1 });
        }

        [HttpGet]
        public IActionResult GetTiktokLogs() => Ok(MockDataService.Instance.TikTokSyncLogs.OrderByDescending(l => l.Timestamp).ToList());

        // 10. AI ASSISTANT
        [HttpGet]
        public IActionResult GetChatHistory() => Ok(MockDataService.Instance.ChatHistory.ToList());

        [HttpPost]
        public IActionResult AskAi([FromBody] AskAiRequest req)
        {
            if (string.IsNullOrEmpty(req.Question)) return BadRequest();

            MockDataService.Instance.ChatHistory.Add(new MockDataService.ChatMessage
            {
                Sender = "User",
                Message = req.Question,
                Timestamp = DateTime.Now
            });

            string reply = "Tôi đã tiếp nhận câu hỏi của bạn. Hệ thống ERP NovaTech đang hiển thị doanh thu tháng này là " + 
                MockDataService.Instance.Orders.Where(o => o.Status == "Hoàn thành").Sum(o => o.Total).ToString("N0") + 
                " đ và có " + MockDataService.Instance.Products.Count(p => p.Stock <= 3) + " sản phẩm sắp hết hàng cần bạn xử lý.";
            
            if (req.Question.Contains("kho", StringComparison.OrdinalIgnoreCase))
            {
                reply = "Báo cáo kho hiện có: " + string.Join(", ", MockDataService.Instance.Products.Select(p => $"{p.Name} (Tồn: {p.Stock})"));
            }
            else if (req.Question.Contains("khuyến mãi", StringComparison.OrdinalIgnoreCase))
            {
                reply = "Mã voucher hoạt động tốt nhất hiện nay là: NOVATECH10 (Giảm 10% đơn từ 500k).";
            }

            var aiMsg = new MockDataService.ChatMessage
            {
                Sender = "AI",
                Message = reply,
                Timestamp = DateTime.Now.AddSeconds(1)
            };
            MockDataService.Instance.ChatHistory.Add(aiMsg);

            return Ok(aiMsg);
        }

        // 11. EMPLOYEES & RBAC
        [HttpGet]
        public IActionResult GetEmployees() => Ok(MockDataService.Instance.Employees.ToList());

        [HttpPost]
        public IActionResult CreateEmployee([FromBody] MockDataService.Employee emp)
        {
            emp.Id = MockDataService.Instance.Employees.Any() ? MockDataService.Instance.Employees.Max(e => e.Id) + 1 : 1;
            emp.JoinedDate = DateTime.Now;
            MockDataService.Instance.Employees.Add(emp);
            return Ok(new { message = "Tạo nhân viên mới thành công!", employee = emp });
        }

        [HttpPost]
        public IActionResult EditEmployee([FromBody] MockDataService.Employee emp)
        {
            var target = MockDataService.Instance.Employees.FirstOrDefault(e => e.Id == emp.Id);
            if (target == null) return NotFound(new { message = "Không tìm thấy nhân viên." });

            target.FullName = emp.FullName;
            target.Email = emp.Email;
            target.Phone = emp.Phone;
            if (!string.IsNullOrEmpty(emp.Password)) target.Password = emp.Password;
            target.Status = emp.Status;
            target.Roles = emp.Roles;

            return Ok(new { message = "Cập nhật nhân sự thành công!", employee = target });
        }

        [HttpPost]
        public IActionResult DeleteEmployee([FromBody] DeleteRequest req)
        {
            var target = MockDataService.Instance.Employees.FirstOrDefault(e => e.Id == req.Id);
            if (target == null) return NotFound();

            MockDataService.Instance.Employees.Remove(target);
            return Ok(new { message = "Đã xóa nhân sự thành công." });
        }

        [HttpGet]
        public IActionResult GetRoles() => Ok(MockDataService.Instance.RolesList.ToList());

        // 12. REPORTS & GENERAL SETTINGS
        [HttpGet]
        public IActionResult GetReports()
        {
            var orders = MockDataService.Instance.Orders.ToList();
            var totalOrders = orders.Count;
            var totalRevenue = orders.Where(o => o.Status == "Hoàn thành").Sum(o => o.Total);
            var completedCount = orders.Count(o => o.Status == "Hoàn thành");
            
            // Channel distribution
            var channelStats = orders.GroupBy(o => o.Channel).Select(g => new { Channel = g.Key, Count = g.Count(), Total = g.Sum(o => o.Total) }).ToList();

            return Ok(new
            {
                totalOrders,
                totalRevenue,
                completedCount,
                channelStats
            });
        }

        [HttpGet]
        public IActionResult GetSettings()
        {
            return Ok(new
            {
                shopName = MockDataService.Instance.ShopName,
                shopLogo = MockDataService.Instance.ShopLogo,
                shopAddress = MockDataService.Instance.ShopAddress,
                shopEmail = MockDataService.Instance.ShopEmail,
                shopHotline = MockDataService.Instance.ShopHotline,
                systemConfig = MockDataService.Instance.SystemConfig
            });
        }

        [HttpPost]
        public IActionResult UpdateSettings([FromBody] UpdateSettingsRequest req)
        {
            MockDataService.Instance.ShopName = req.ShopName;
            MockDataService.Instance.ShopAddress = req.ShopAddress;
            MockDataService.Instance.ShopEmail = req.ShopEmail;
            MockDataService.Instance.ShopHotline = req.ShopHotline;
            MockDataService.Instance.SystemConfig = req.SystemConfig;
            if (!string.IsNullOrEmpty(req.ShopLogo))
            {
                MockDataService.Instance.ShopLogo = req.ShopLogo;
            }

            return Ok(new { message = "Cập nhật cấu hình cửa hàng thành công!" });
        }

        // REQUEST CLASSES
        public class LoginRequest
        {
            public string Email { get; set; } = "";
            public string Password { get; set; } = "";
        }

        public class ChangePasswordRequest
        {
            public string OldPassword { get; set; } = "";
            public string NewPassword { get; set; } = "";
        }

        public class DeleteRequest
        {
            public int Id { get; set; }
        }

        public class UpdateDiscountRequest
        {
            public int Id { get; set; }
            public decimal DiscountPrice { get; set; }
            public int Hours { get; set; }
        }

        public class StockAdjustRequest
        {
            public string ProductSKU { get; set; } = "";
            public int Quantity { get; set; }
            public string Note { get; set; } = "";
        }

        public class POSOrderRequest
        {
            public List<int> ProductIds { get; set; } = new();
            public List<int> Quantities { get; set; } = new();
            public string? CustomerName { get; set; }
            public string? CustomerPhone { get; set; }
            public string? PaymentMethod { get; set; }
        }

        public class OnlineOrderItem
        {
            public int ProductId { get; set; }
            public int Quantity { get; set; }
        }

        public class OnlineOrderRequest
        {
            public string CustomerName { get; set; } = "";
            public string CustomerPhone { get; set; } = "";
            public string CustomerAddress { get; set; } = "";
            public string PaymentMethod { get; set; } = "COD";
            public string? Note { get; set; }
            public List<OnlineOrderItem> Items { get; set; } = new();
            public string? VoucherCode { get; set; }
            public decimal Discount { get; set; } = 0;
        }

        public class ApiApplyVoucherRequest
        {
            public string Code { get; set; } = "";
            public List<OnlineOrderItem> CartItems { get; set; } = new();
        }

        public class SyncTiktokRequest
        {
            public string? SyncType { get; set; }
        }

        public class UpdateOrderStatusRequest
        {
            public int Id { get; set; }
            public string Status { get; set; } = "";
        }

        public class AskAiRequest
        {
            public string Question { get; set; } = "";
        }

        public class UpdateSettingsRequest
        {
            public string ShopName { get; set; } = "";
            public string ShopLogo { get; set; } = "";
            public string ShopAddress { get; set; } = "";
            public string ShopEmail { get; set; } = "";
            public string ShopHotline { get; set; } = "";
            public string SystemConfig { get; set; } = "";
        }
    }
}
