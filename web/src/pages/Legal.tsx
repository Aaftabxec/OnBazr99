import { Link } from 'react-router-dom'

const UPDATED = '24 December 2026'

export function Privacy() {
  return (
    <div className="panel legal">
      <h2>Privacy policy</h2>
      <p className="muted">Last updated {UPDATED}</p>
      <p>OnBazr is a directory of local businesses across India, and a place where shops can have their own website. This page explains what information we keep, why, and who sees it.</p>

      <h3>What we collect</h3>
      <ul>
        <li><strong>Shoppers browsing the directory</strong> give us nothing. You do not need an account to search or to visit a shop.</li>
        <li><strong>Accounts:</strong> your name and email address, and a password. We keep only a scrambled form of the password, never the password itself.</li>
        <li><strong>Shop owners:</strong> the shop details you give us (name, area, tagline, keywords, products, photos, contact details). The website and listing are public, so anything you put there can be seen by anyone.</li>
        <li><strong>Orders:</strong> if you order from a shop's website, we keep your name, phone number, the address and note you type, and what you ordered.</li>
        <li><strong>Payments of the yearly fee:</strong> the amount, date and reference of each payment. Card, UPI and bank details are entered with our payment provider (Razorpay) and never reach OnBazr.</li>
      </ul>

      <h3>How we use it</h3>
      <ul>
        <li>To run your account, the directory and shop websites.</li>
        <li>To send you emails you need: sign-in and account emails, an alert when a shop gets an order, and reminders when a shop's year is about to end.</li>
        <li>To pass an order to the shop you ordered from, so they can contact you.</li>
        <li>To help you pick a place: if you use the location box, the text you type there is sent to a free place-search service (Photon, which uses OpenStreetMap data) so it can suggest places. Nothing else about you is sent. If you press "Use my current location", your browser asks your permission first, and your position is sent once to the same service to find the place name. We do not keep it.</li>
        <li>To keep the service safe, for example by limiting how many sign-ups and orders can be made in an hour.</li>
      </ul>
      <p>We do not sell your information and we do not show advertising.</p>

      <h3>Who sees it</h3>
      <ul>
        <li><strong>The shop</strong> you order from sees your order and the details you gave. They are responsible for how they use them, for example to call you about the order.</li>
        <li><strong>The OnBazr team</strong> can see accounts, shops and orders in order to run and support the service.</li>
        <li><strong>Service providers</strong> that help us run OnBazr: our hosting provider, our email provider, and Razorpay for payments.</li>
        <li>We share information with authorities only when the law requires it.</li>
      </ul>

      <h3>Storage on your device</h3>
      <p>We do not use advertising or tracking cookies. Your sign-in is kept in your browser for the session and is removed when you sign out or close the tab. A shop's cart is kept in your browser so it is still there if you reload the page.</p>

      <h3>Keeping and deleting</h3>
      <p>We keep your information while your account or shop is active, and for as long as we need it for payment records and to settle any dispute. You can ask us to see, correct or delete the information we hold about you, and we will do so unless the law or an open dispute says we must keep it.</p>

      <h3>Changes</h3>
      <p>If we change this page, the date above changes. Please see also our <Link to="/terms">terms of use</Link>.</p>
    </div>
  )
}

export function Terms() {
  return (
    <div className="panel legal">
      <h2>Terms of use</h2>
      <p className="muted">Last updated {UPDATED}</p>
      <p>By using OnBazr you agree to these terms. If you do not agree, please do not use the service.</p>

      <h3>What OnBazr is</h3>
      <p>OnBazr is a directory of local businesses and a service that hosts shops' websites. OnBazr is not a seller. Shops are independent businesses, and they alone are responsible for what they sell.</p>

      <h3>Shoppers</h3>
      <ul>
        <li>An order placed on a shop's website is an agreement between you and that shop. OnBazr is not part of it.</li>
        <li>You pay the shop directly, at the shop or on delivery. OnBazr does not take payment for orders.</li>
        <li>Prices, stock, delivery and returns are the shop's responsibility. The total shown on a cart is a guide, and the shop confirms the final price with you.</li>
        <li>Please give a real phone number and do not place false orders.</li>
      </ul>

      <h3>Shop owners</h3>
      <ul>
        <li>The fee is Rs 5,000 plus GST for one year. A paid year keeps your website and listing public. When the year ends and is not renewed, they stop being shown, and your content is kept so renewing brings it back.</li>
        <li>You must have the right to everything you upload or write, including photos, names and logos.</li>
        <li>You must give true information, honour the prices you show, and deal fairly with customers who order from you.</li>
        <li>You must not sell or promote anything illegal, harmful or misleading, and you must not upload code or files meant to harm others.</li>
        <li>Keep your password private. You are responsible for what is done with your account and the team logins you add.</li>
      </ul>

      <h3>What we may do</h3>
      <p>We may remove content, suspend a shop or close an account that breaks these terms, is unpaid, or puts others at risk. We may change or stop parts of the service, and we will try to give notice of big changes.</p>

      <h3>Our responsibility</h3>
      <p>We work to keep OnBazr available and accurate, but we cannot promise it will never be interrupted or free of mistakes. As far as the law allows, OnBazr is not responsible for what shops sell, for dealings between shoppers and shops, or for losses that come from using the service. Nothing here limits any right you have under law that cannot be limited.</p>

      <h3>Law</h3>
      <p>These terms are governed by the laws of India.</p>
      <p>See also our <Link to="/privacy">privacy policy</Link>.</p>
    </div>
  )
}
